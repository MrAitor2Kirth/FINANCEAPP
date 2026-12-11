using System.Collections.Concurrent;
using System.Globalization;
using FINANCEAPP.Data;
using FINANCEAPP.Models;
using Microsoft.EntityFrameworkCore;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Noticias financieras (SPEC-26-01). Descarga los RSS del catálogo y de las empresas fuera de la BD, agrupa las
    /// noticias en historias sin duplicados (mismo enlace o titulares parecidos en 48 h), las clasifica por entidad y
    /// empresa y calcula la relevancia con NewsRules. Cada acceso a la BD pasa por <see cref="DbAccessGate"/>.
    /// </summary>
    public class NewsService : INewsService
    {
        private const string LastUpdateKey = "News.LastUpdate";
        private const string AiEnabledKey = "News.AiEnabled";
        private const int MaxAiStories = 100;
        private const string YahooPublisher = "Yahoo Finance";

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Última descarga de cada empresa en esta ejecución (RF-7): no se repite antes de una hora
        private static readonly ConcurrentDictionary<string, DateTime> CompanyRefreshes = new();

        private readonly AppDbContext _context;
        private readonly HttpClient _httpClient;
        private readonly DbAccessGate _gate;
        private readonly IClaudeApiKeyStore _aiKeyStore;
        private readonly INewsAiScorer _aiScorer;
        private readonly IExchangeRateService _exchangeRates;

        public NewsService(AppDbContext context, HttpClient httpClient, DbAccessGate gate, IClaudeApiKeyStore aiKeyStore, INewsAiScorer aiScorer,
            IExchangeRateService exchangeRates)
        {
            _exchangeRates = exchangeRates;
            _context = context;
            _httpClient = httpClient;
            _gate = gate;
            _aiKeyStore = aiKeyStore;
            _aiScorer = aiScorer;

            if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
            {
                _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) FINANCEAPP/1.0");
            }
        }

        private sealed record NewsJob(string Name, string Url, string DefaultPublisher, string Channel, bool EconomicFilter,
            int? MaxAgeDays, string? EntityKey, NewsCompanyTarget? Company, bool RequireEntityInTitle = false)
        {
            public bool IsGoogle => Url.Contains("news.google.com", StringComparison.OrdinalIgnoreCase);
        }

        // ================================================================== Estado y ajustes

        public async Task<NewsStatus> GetStatusAsync()
        {
            var hasKey = await _aiKeyStore.HasKeyAsync();
            return await _gate.RunAsync(async () =>
            {
                var rows = await LoadSettingsAsync();
                return new NewsStatus
                {
                    LastUpdate = ParseDate(rows.GetValueOrDefault(LastUpdateKey)),
                    AiEnabled = rows.GetValueOrDefault(AiEnabledKey) == "true",
                    HasAiKey = hasKey,
                    StoryCount = await _context.NewsStories.AsNoTracking().CountAsync()
                };
            });
        }

        public Task<bool> IsRefreshDueAsync() =>
            _gate.RunAsync(async () =>
            {
                var last = ParseDate((await LoadSettingsAsync()).GetValueOrDefault(LastUpdateKey));
                return !last.HasValue || DateTime.Now - last.Value >= NewsRules.AutoRefreshInterval;
            });

        public Task<AppSettingResult> SaveAiEnabledAsync(bool enabled) =>
            _gate.RunAsync(async () =>
            {
                try
                {
                    await SetSettingAsync(AiEnabledKey, enabled ? "true" : "false");
                    await _context.SaveChangesAsync();
                    return AppSettingResult.Ok();
                }
                catch (Exception ex)
                {
                    DiscardPendingChanges();
                    Console.WriteLine($"Error al guardar el ajuste de IA de noticias: {ex.Message}");
                    return AppSettingResult.Fail("No se pudo guardar el ajuste de puntuación con IA.");
                }
            });

        // ================================================================== Descarga (RF-3 y RF-7)

        public async Task<NewsRefreshSummary> RefreshAsync(bool force, IProgress<NewsRefreshProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                if (!force && !await IsRefreshDueAsync())
                {
                    return new NewsRefreshSummary { Skipped = true };
                }

                var targets = await _gate.RunAsync(() => LoadTargetsAsync(), cancellationToken);
                var jobs = CatalogJobs().ToList();
                foreach (var target in targets.Where(t => t.IsInvested || (t.Symbol != null && !t.IsCatalog)))
                {
                    jobs.AddRange(CompanyJobs(target));
                }

                var summary = await RunJobsAsync(jobs, new NewsCompanyMatcher(targets), progress, cancellationToken);
                if (!summary.Cancelled)
                {
                    await _gate.RunAsync(async () =>
                    {
                        try
                        {
                            await SetSettingAsync(LastUpdateKey, DateTime.Now.ToString("O", Inv));
                            await _context.SaveChangesAsync();
                        }
                        catch (Exception ex)
                        {
                            DiscardPendingChanges();
                            Console.WriteLine($"Error al guardar la fecha de descarga de noticias: {ex.Message}");
                        }
                    }, cancellationToken);
                }

                return summary;
            }
            catch (OperationCanceledException)
            {
                return new NewsRefreshSummary { Cancelled = true };
            }
        }

        public async Task<NewsRefreshSummary> RefreshCompanyAsync(int? companyId, string? symbol, CancellationToken cancellationToken = default)
        {
            try
            {
                var targets = await _gate.RunAsync(() => LoadTargetsAsync(), cancellationToken);
                var target = companyId.HasValue
                    ? targets.FirstOrDefault(t => t.CompanyId == companyId)
                    : targets.FirstOrDefault(t => string.Equals(t.Symbol, symbol, StringComparison.OrdinalIgnoreCase));
                if (target is { IsCatalog: true })
                {
                    target = new NewsCompanyTarget { Symbol = target.Symbol, Name = target.Name, Ticker = target.Ticker, CountryCode = target.CountryCode };
                    target.Terms = NewsRules.CompanyTerms(target.Name, target.Ticker);
                }
                if (target == null)
                {
                    return new NewsRefreshSummary { Skipped = true };
                }

                if (CompanyRefreshes.TryGetValue(target.Key, out var last) && DateTime.Now - last < NewsRules.CompanyRefreshInterval)
                {
                    return new NewsRefreshSummary { Skipped = true };
                }

                var summary = await RunJobsAsync(CompanyJobs(target).ToList(), new NewsCompanyMatcher(targets), null, cancellationToken);
                if (!summary.Cancelled && summary.Errors.Count == 0)
                {
                    CompanyRefreshes[target.Key] = DateTime.Now;
                }

                return summary;
            }
            catch (OperationCanceledException)
            {
                return new NewsRefreshSummary { Cancelled = true };
            }
        }

        private static IEnumerable<NewsJob> CatalogJobs() =>
            NewsSourceCatalog.Entities.SelectMany(entity => entity.Channels.Select(channel =>
                new NewsJob(channel.Label, channel.Url, entity.Name, NewsRules.ChannelSource, channel.EconomicFilter,
                    channel.MaxAgeDays, entity.Key, null, channel.RequireEntityInTitle)));

        private static IEnumerable<NewsJob> CompanyJobs(NewsCompanyTarget target)
        {
            var ticker = target.Ticker?.Trim();
            if (!string.IsNullOrEmpty(ticker) && !ticker.StartsWith('^') && !ticker.Contains('='))
            {
                yield return new NewsJob($"{target.Name} · Yahoo", NewsSourceCatalog.YahooHeadlines(ticker), YahooPublisher,
                    NewsRules.ChannelCompany, false, null, null, target);
            }

            var searchName = target.Terms.FirstOrDefault(t => t.Length >= 3 && !t.All(char.IsUpper)) ?? target.Name;
            if (!string.IsNullOrWhiteSpace(searchName) && searchName.Length >= 3)
            {
                yield return new NewsJob($"{target.Name} · Google News",
                    NewsSourceCatalog.GoogleNews($"\"{searchName}\" when:7d", NewsSourceCatalog.EditionFor(target.CountryCode)),
                    target.Name, NewsRules.ChannelCompany, false, null, null, target);
            }
        }

        /// <summary>
        /// Recorre los canales en secuencia: descarga y filtra fuera de la BD y guarda cada canal con la puerta. Un canal
        /// que falla se anota y se sigue.
        /// </summary>
        private async Task<NewsRefreshSummary> RunJobsAsync(List<NewsJob> jobs, NewsCompanyMatcher matcher,
            IProgress<NewsRefreshProgress>? progress, CancellationToken cancellationToken)
        {
            var summary = new NewsRefreshSummary();
            var lastWasGoogle = false;
            for (var index = 0; index < jobs.Count; index++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    summary.Cancelled = true;
                    break;
                }

                var job = jobs[index];
                progress?.Report(new NewsRefreshProgress { Done = index, Total = jobs.Count, Name = job.Name });
                summary.Channels++;

                if (job.IsGoogle && lastWasGoogle)
                {
                    await Task.Delay(NewsRules.GooglePause, cancellationToken);
                }

                lastWasGoogle = job.IsGoogle;
                var (items, error) = await DownloadAsync(job, matcher, cancellationToken);
                if (error != null)
                {
                    summary.Errors.Add($"{job.Name}: {error}");
                    continue;
                }

                if (items!.Count == 0)
                {
                    continue;
                }

                var (newArticles, newStories, saveError) = await _gate.RunAsync(() => MergeAsync(items, job, matcher), cancellationToken);
                if (saveError != null)
                {
                    summary.Errors.Add($"{job.Name}: {saveError}");
                    continue;
                }

                summary.NewArticles += newArticles;
                summary.NewStories += newStories;
            }

            progress?.Report(new NewsRefreshProgress { Done = jobs.Count, Total = jobs.Count, Name = string.Empty });
            return summary;
        }

        private async Task<(List<NewsFeedItem>? Items, string? Error)> DownloadAsync(NewsJob job, NewsCompanyMatcher matcher,
            CancellationToken cancellationToken)
        {
            string content;
            try
            {
                using var response = await _httpClient.GetAsync(job.Url, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return (null, $"respuesta {(int)response.StatusCode}");
                }

                content = await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (TaskCanceledException)
            {
                return (null, "tardó demasiado en responder");
            }
            catch (HttpRequestException)
            {
                return (null, "sin conexión");
            }

            var now = DateTime.Now;
            var items = NewsFeedReader.Parse(content, job.DefaultPublisher, now);
            if (items == null)
            {
                return (null, "no devolvió un RSS válido");
            }

            var entity = NewsSourceCatalog.Find(job.EntityKey);
            var filtered = items.Where(item =>
            {
                if (NewsRules.IsNoise(item.Title, job.IsGoogle))
                {
                    return false;
                }

                if (job.RequireEntityInTitle && entity != null && !DetectEntities(item.Title).Contains(entity.Key))
                {
                    return false;
                }

                if (job.MaxAgeDays.HasValue && (item.DateEstimated || item.PublishedAt < now.AddDays(-job.MaxAgeDays.Value)))
                {
                    return false;
                }

                if (!job.EconomicFilter)
                {
                    return true;
                }

                return NewsRules.IsEconomic($"{item.Title} {item.Summary}")
                       || matcher.Match(item.Title, item.Summary).Count > 0
                       || DetectEntities(item.Title).Any(key => key != entity?.Key);
            }).ToList();

            return (filtered, null);
        }

        /// <summary>Entidades del catálogo que aparecen por su nombre en un titular</summary>
        private static IEnumerable<string> DetectEntities(string title)
        {
            var text = NewsRules.RemoveDiacritics(title);
            return NewsSourceCatalog.Entities
                .Where(e => e.Aliases.Any(alias => NewsRules.ContainsTerm(text, alias)))
                .Select(e => e.Key);
        }

        // ================================================================== Agrupación (RF-4)

        private sealed class StoryState
        {
            public NewsStory Story = null!;
            public List<(string Identity, decimal Weight)> Publishers = new();
            public List<(string Title, decimal Weight, DateTime PublishedAt)> Titles = new();
            public HashSet<string> Entities = new(StringComparer.Ordinal);
            public HashSet<string> Companies = new(StringComparer.Ordinal);
            public bool Touched;
        }

        /// <summary>
        /// Guarda las noticias de un canal en una transacción: ignora los enlaces ya guardados (pero suma a su historia la
        /// entidad y las empresas del canal), une cada noticia a la historia de titular más parecido de ±48 h o crea una, y
        /// recalcula el peso, las palabras clave y el titular de las historias tocadas
        /// </summary>
        private async Task<(int NewArticles, int NewStories, string? Error)> MergeAsync(List<NewsFeedItem> rawItems, NewsJob job,
            NewsCompanyMatcher matcher)
        {
            var items = rawItems.GroupBy(i => i.Url, StringComparer.Ordinal).Select(g => g.First()).ToList();
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var urls = items.Select(i => i.Url).ToList();
                var existing = await _context.NewsArticles.AsNoTracking()
                    .Where(a => urls.Contains(a.Url))
                    .Select(a => new { a.Url, a.StoryId })
                    .ToListAsync();
                var existingByUrl = existing.ToDictionary(e => e.Url, e => e.StoryId, StringComparer.Ordinal);

                var from = items.Min(i => i.PublishedAt) - NewsRules.StoryWindow;
                var to = items.Max(i => i.PublishedAt) + NewsRules.StoryWindow;
                var existingIds = existing.Select(e => e.StoryId).Distinct().ToList();
                var stories = await _context.NewsStories
                    .Where(s => (s.FirstPublishedAt >= from && s.FirstPublishedAt <= to) || existingIds.Contains(s.Id))
                    .ToListAsync();
                var states = await LoadStatesAsync(stories);

                var newArticles = new List<(NewsArticle Article, StoryState State)>();
                var newEntities = new List<(string Key, StoryState State)>();
                var newCompanies = new List<(NewsCompanyTarget Target, StoryState State)>();
                var created = 0;

                foreach (var item in items)
                {
                    var publisherEntity = NewsSourceCatalog.ResolvePublisher(item.Publisher, item.PublisherUrl);
                    var entityKeys = DetectEntities(item.Title).ToList();
                    if (job.EntityKey != null)
                    {
                        entityKeys.Add(job.EntityKey);
                    }

                    if (publisherEntity != null)
                    {
                        entityKeys.Add(publisherEntity.Key);
                    }

                    var companies = matcher.Match(item.Title, item.Summary);
                    if (job.Company != null && companies.All(c => c.Key != job.Company.Key))
                    {
                        companies.Add(job.Company);
                    }

                    StoryState state;
                    if (existingByUrl.TryGetValue(item.Url, out var storyId))
                    {
                        state = states.FirstOrDefault(s => s.Story.Id == storyId)!;
                        if (state == null)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        var normalized = NewsRules.NormalizeTitle(item.Title);
                        state = states
                            .Where(s => Math.Abs((s.Story.FirstPublishedAt - item.PublishedAt).TotalHours) <= NewsRules.StoryWindow.TotalHours
                                        || Math.Abs((s.Story.LastPublishedAt - item.PublishedAt).TotalHours) <= NewsRules.StoryWindow.TotalHours)
                            .Select(s => (State: s, Similarity: NewsRules.Similarity(s.Story.NormalizedTitle, normalized)))
                            .Where(x => x.Similarity >= NewsRules.SimilarityThreshold)
                            .OrderByDescending(x => x.Similarity)
                            .Select(x => x.State)
                            .FirstOrDefault()!;

                        if (state == null)
                        {
                            var story = new NewsStory
                            {
                                StoryDate = item.PublishedAt.Date,
                                FirstPublishedAt = item.PublishedAt,
                                LastPublishedAt = item.PublishedAt,
                                Title = item.Title,
                                NormalizedTitle = normalized,
                                CreatedAt = DateTime.Now,
                                UpdatedAt = DateTime.Now
                            };
                            _context.NewsStories.Add(story);
                            state = new StoryState { Story = story };
                            states.Add(state);
                            created++;
                        }

                        var weight = publisherEntity?.Weight ?? NewsRules.OtherPublisherWeight;
                        newArticles.Add((new NewsArticle
                        {
                            SourceKey = publisherEntity?.Key,
                            Publisher = item.Publisher,
                            Title = item.Title,
                            Summary = item.Summary,
                            Url = item.Url,
                            PublishedAt = item.PublishedAt,
                            DateEstimated = item.DateEstimated,
                            Channel = job.Channel,
                            FetchedAt = DateTime.Now
                        }, state));
                        state.Publishers.Add((NewsRules.PublisherIdentity(publisherEntity?.Key, item.Publisher), weight));
                        state.Titles.Add((item.Title, weight, item.PublishedAt));

                        if (item.PublishedAt < state.Story.FirstPublishedAt)
                        {
                            state.Story.FirstPublishedAt = item.PublishedAt;
                            state.Story.StoryDate = item.PublishedAt.Date;
                        }

                        if (item.PublishedAt > state.Story.LastPublishedAt)
                        {
                            state.Story.LastPublishedAt = item.PublishedAt;
                        }

                        if (state.Story.AiScore.HasValue)
                        {
                            state.Story.AiStale = true;
                        }

                        state.Touched = true;
                    }

                    foreach (var key in entityKeys.Distinct())
                    {
                        if (state.Entities.Add(key))
                        {
                            newEntities.Add((key, state));
                            state.Touched = true;
                        }
                    }

                    foreach (var company in companies)
                    {
                        if (state.Companies.Add(company.Key))
                        {
                            newCompanies.Add((company, state));
                        }
                    }
                }

                // Las historias nuevas necesitan su Id antes de enlazar sus noticias
                await _context.SaveChangesAsync();

                foreach (var (article, state) in newArticles)
                {
                    article.StoryId = state.Story.Id;
                    _context.NewsArticles.Add(article);
                }

                foreach (var (key, state) in newEntities)
                {
                    _context.NewsStoryEntities.Add(new NewsStoryEntity { StoryId = state.Story.Id, EntityKey = key });
                }

                foreach (var (target, state) in newCompanies)
                {
                    _context.NewsStoryCompanies.Add(new NewsStoryCompany { StoryId = state.Story.Id, CompanyId = target.CompanyId, Symbol = target.Symbol });
                }

                foreach (var state in states.Where(s => s.Touched))
                {
                    state.Story.SourceWeight = NewsRules.SourceWeight(state.Publishers, state.Entities);
                    state.Story.HasKeywords = state.Titles.Any(t => NewsRules.HasMarketKeywords(t.Title));
                    var best = state.Titles
                        .OrderByDescending(t => t.Weight)
                        .ThenBy(t => t.PublishedAt)
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(best.Title))
                    {
                        state.Story.Title = best.Title;
                    }

                    state.Story.UpdatedAt = DateTime.Now;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                DetachNews();
                return (newArticles.Count, created, null);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                DiscardPendingChanges();
                DetachNews();
                Console.WriteLine($"Error al guardar las noticias de {job.Name}: {ex.Message}");
                return (0, 0, "no se pudieron guardar");
            }
        }

        /// <summary>Estado de agrupación de las historias candidatas: sus medios, titulares, entidades y empresas</summary>
        private async Task<List<StoryState>> LoadStatesAsync(List<NewsStory> stories)
        {
            var ids = stories.Select(s => s.Id).ToList();
            var articles = await _context.NewsArticles.AsNoTracking()
                .Where(a => ids.Contains(a.StoryId))
                .Select(a => new { a.StoryId, a.SourceKey, a.Publisher, a.Title, a.PublishedAt })
                .ToListAsync();
            var entities = await _context.NewsStoryEntities.AsNoTracking()
                .Where(e => ids.Contains(e.StoryId))
                .Select(e => new { e.StoryId, e.EntityKey })
                .ToListAsync();
            var companies = await _context.NewsStoryCompanies.AsNoTracking()
                .Where(c => ids.Contains(c.StoryId))
                .Select(c => new { c.StoryId, c.CompanyId, c.Symbol })
                .ToListAsync();

            return stories.Select(story =>
            {
                var state = new StoryState { Story = story };
                foreach (var article in articles.Where(a => a.StoryId == story.Id))
                {
                    var weight = NewsSourceCatalog.Find(article.SourceKey)?.Weight ?? NewsRules.OtherPublisherWeight;
                    state.Publishers.Add((NewsRules.PublisherIdentity(article.SourceKey, article.Publisher), weight));
                    state.Titles.Add((article.Title, weight, article.PublishedAt));
                }

                foreach (var entity in entities.Where(e => e.StoryId == story.Id))
                {
                    state.Entities.Add(entity.EntityKey);
                }

                foreach (var company in companies.Where(c => c.StoryId == story.Id))
                {
                    state.Companies.Add(company.CompanyId.HasValue ? $"c:{company.CompanyId}" : $"s:{company.Symbol}");
                }

                return state;
            }).ToList();
        }

        // ================================================================== Lectura (RF-5, RF-6, RF-7 y RF-10)

        public Task<NewsDayView> GetDayAsync(DateTime day, bool orderByAi) =>
            _gate.RunAsync(async () =>
            {
                var date = day.Date;
                var stories = await _context.NewsStories.AsNoTracking().Where(s => s.StoryDate == date).ToListAsync();
                var context = await LoadReadContextAsync();
                var views = await BuildViewsAsync(stories, context);
                var result = new NewsDayView
                {
                    TotalStories = views.Count,
                    Mine = Order(views.Where(v => v.IsMine), orderByAi).ToList(),
                    Market = Order(views.Where(v => !v.IsMine), orderByAi).Take(NewsRules.MarketCount).ToList(),
                    Outside = await BuildOutsideAsync(date, views, context)
                };

                // Nombres que se repiten (RF-12): titulares del día por familia de medio, sin empresas ni entidades conocidas
                var titles = views.SelectMany(v => v.Articles.Select(a => (a.Title, NewsRules.PublisherFamily(a.Publisher)))).ToList();
                result.RepeatedNames = NewsRules.RepeatedNames(titles, context.IsKnownName);
                return result;
            });

        /// <summary>
        /// Las 3 empresas del catálogo que más ruido hacen el día (spec sección 11): ruido = medios distintos + gestoras de
        /// sus historias; solo cuentan si llegan al mínimo y al menos doblan su ruido habitual de los 7 días anteriores
        /// </summary>
        private async Task<List<NewsOutsideView>> BuildOutsideAsync(DateTime date, List<NewsStoryView> views, NewsReadContext context)
        {
            var today = views.Where(v => !v.IsMine && v.CatalogSymbols.Count > 0)
                .SelectMany(v => v.CatalogSymbols.Select(s => (Symbol: s, View: v)))
                .GroupBy(x => x.Symbol, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Symbol: g.Key, Views: g.Select(x => x.View).ToList(), Noise: Noise(g.Select(x => x.View))))
                .Where(x => x.Noise >= NewsRules.OutsideMinimumNoise)
                .ToList();
            if (today.Count == 0)
            {
                return new List<NewsOutsideView>();
            }

            var symbols = today.Select(t => t.Symbol).ToList();
            var since = date.AddDays(-NewsRules.UsualNoiseDays);
            var previous = await (from link in _context.NewsStoryCompanies.AsNoTracking()
                                  join story in _context.NewsStories.AsNoTracking() on link.StoryId equals story.Id
                                  where link.Symbol != null && symbols.Contains(link.Symbol) && story.StoryDate >= since && story.StoryDate < date
                                  select new { link.Symbol, story.StoryDate, link.StoryId }).ToListAsync();
            var previousIds = previous.Select(p => p.StoryId).Distinct().ToList();
            var previousArticles = await _context.NewsArticles.AsNoTracking()
                .Where(a => previousIds.Contains(a.StoryId))
                .Select(a => new { a.StoryId, a.SourceKey, a.Publisher })
                .ToListAsync();
            var previousEntities = await _context.NewsStoryEntities.AsNoTracking()
                .Where(e => previousIds.Contains(e.StoryId))
                .Select(e => new { e.StoryId, e.EntityKey })
                .ToListAsync();

            decimal Usual(string symbol)
            {
                var byDay = previous.Where(p => string.Equals(p.Symbol, symbol, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(p => p.StoryDate)
                    .Select(g =>
                    {
                        var ids = g.Select(p => p.StoryId).ToHashSet();
                        var media = NewsRules.MediaWeights(previousArticles.Where(a => ids.Contains(a.StoryId)).Select(a => (a.SourceKey, a.Publisher))).Count;
                        var managers = previousEntities.Where(e => ids.Contains(e.StoryId) && NewsSourceCatalog.Find(e.EntityKey)?.Kind == NewsEntityKind.AssetManager)
                            .Select(e => e.EntityKey).Distinct().Count();
                        return media + managers;
                    });
                return byDay.Sum() / (decimal)NewsRules.UsualNoiseDays;
            }

            return today
                .Select(t => (t.Symbol, t.Views, t.Noise, Usual: Usual(t.Symbol)))
                .Where(t => t.Noise >= 2 * t.Usual)
                .OrderByDescending(t => t.Noise - t.Usual)
                .ThenByDescending(t => t.Noise)
                .Take(NewsRules.OutsideCount)
                .Select(t => new NewsOutsideView
                {
                    Symbol = t.Symbol,
                    Name = context.CatalogNames.GetValueOrDefault(t.Symbol) ?? t.Symbol,
                    Noise = t.Noise,
                    UsualNoise = Math.Round(t.Usual, 1),
                    Stories = t.Views.Count,
                    Best = t.Views.OrderByDescending(v => v.Relevance).ThenByDescending(v => v.FirstPublishedAt).First()
                })
                .ToList();
        }

        /// <summary>Ruido de unas historias: medios distintos (por familia) + gestoras distintas</summary>
        private static int Noise(IEnumerable<NewsStoryView> views)
        {
            var list = views.ToList();
            var media = list.SelectMany(v => v.MediaFamilies).Distinct().Count();
            var managers = list.SelectMany(v => v.AssetManagerKeys).Distinct().Count();
            return media + managers;
        }

        public Task<List<NewsStoryView>> SearchAsync(NewsFilter filter) =>
            _gate.RunAsync(async () =>
            {
                var query = _context.NewsStories.AsNoTracking();
                if (filter.EntityKey != null)
                {
                    query = query.Where(s => _context.NewsStoryEntities.Any(e => e.StoryId == s.Id && e.EntityKey == filter.EntityKey));
                }

                if (filter.EntityKind.HasValue)
                {
                    var keys = NewsSourceCatalog.Entities.Where(e => e.Kind == filter.EntityKind).Select(e => e.Key).ToList();
                    query = query.Where(s => _context.NewsStoryEntities.Any(e => e.StoryId == s.Id && keys.Contains(e.EntityKey)));
                }

                if (filter.CompanyId.HasValue)
                {
                    query = query.Where(s => _context.NewsStoryCompanies.Any(c => c.StoryId == s.Id && c.CompanyId == filter.CompanyId));
                }

                if (!string.IsNullOrEmpty(filter.Symbol))
                {
                    query = query.Where(s => _context.NewsStoryCompanies.Any(c => c.StoryId == s.Id && c.Symbol == filter.Symbol));
                }

                if (filter.From.HasValue)
                {
                    var from = filter.From.Value.Date;
                    query = query.Where(s => s.StoryDate >= from);
                }

                if (filter.To.HasValue)
                {
                    var to = filter.To.Value.Date;
                    query = query.Where(s => s.StoryDate <= to);
                }

                var stories = await query.OrderByDescending(s => s.FirstPublishedAt).Take(NewsRules.MaxSearchResults).ToListAsync();
                var views = await BuildViewsAsync(stories, await LoadReadContextAsync());
                return views.OrderByDescending(v => v.StoryDate)
                    .ThenByDescending(v => v.Relevance)
                    .ThenByDescending(v => v.FirstPublishedAt)
                    .ToList();
            });

        /// <summary>Inicio (RF-10, ampliado): las 5 de más puntuación de tus empresas y, si faltan, las de Mercado</summary>
        public Task<NewsHomeView> GetHomeAsync() =>
            _gate.RunAsync(async () =>
            {
                var today = DateTime.Today;
                var lastDay = await _context.NewsStories.AsNoTracking()
                    .Where(s => s.StoryDate <= today)
                    .OrderByDescending(s => s.StoryDate)
                    .Select(s => (DateTime?)s.StoryDate)
                    .FirstOrDefaultAsync();
                if (!lastDay.HasValue)
                {
                    return new NewsHomeView();
                }

                var day = lastDay.Value.Date;
                var stories = await _context.NewsStories.AsNoTracking().Where(s => s.StoryDate == day).ToListAsync();
                var views = await BuildViewsAsync(stories, await LoadReadContextAsync());
                var mine = Order(views.Where(v => v.IsMine), false).Take(NewsRules.HomeCount).ToList();
                var market = Order(views.Where(v => !v.IsMine), false).Take(NewsRules.HomeCount - mine.Count);
                return new NewsHomeView { Day = day, Stories = mine.Concat(market).ToList() };
            });

        public Task<List<NewsCompanyOption>> GetCompanyOptionsAsync() =>
            _gate.RunAsync(async () =>
            {
                var targets = await LoadTargetsAsync(includeCatalog: false);
                return targets
                    .Select(t => new NewsCompanyOption { CompanyId = t.CompanyId, Symbol = t.Symbol, Name = t.CompanyId.HasValue ? t.Name : $"{t.Name} (seguimiento)" })
                    .OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            });

        private static IEnumerable<NewsStoryView> Order(IEnumerable<NewsStoryView> views, bool orderByAi) =>
            orderByAi
                ? views.OrderByDescending(v => v.AiScore.HasValue).ThenByDescending(v => v.AiScore ?? 0)
                    .ThenByDescending(v => v.Relevance).ThenByDescending(v => v.FirstPublishedAt)
                : views.OrderByDescending(v => v.Relevance).ThenByDescending(v => v.FirstPublishedAt);

        /// <summary>Lo que hace falta para puntuar al leer: tus empresas, su peso, tus valores de seguimiento y el catálogo</summary>
        private sealed class NewsReadContext
        {
            public Dictionary<int, string> CompanyNames = new();
            public Dictionary<int, decimal> Weights = new();
            public Dictionary<int, List<string>> CompanyTerms = new();
            public Dictionary<string, string> WatchNames = new(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, string> CatalogNames = new(StringComparer.OrdinalIgnoreCase);
            public List<string> KnownNames = new();

            /// <summary>Un nombre es conocido si coincide por palabras con una empresa, un valor o una entidad</summary>
            public bool IsKnownName(string phrase)
            {
                var folded = " " + NewsRules.Fold(phrase) + " ";
                return KnownNames.Any(known => known.Contains(folded) || folded.Contains(known));
            }
        }

        private async Task<NewsReadContext> LoadReadContextAsync()
        {
            var context = new NewsReadContext();
            var companies = await _context.CompanyDetails.AsNoTracking().ToListAsync();
            foreach (var company in companies)
            {
                context.CompanyNames[company.Id] = company.Name;
                context.CompanyTerms[company.Id] = NewsRules.CompanyTerms(company.Name, company.Ticker);
            }

            try
            {
                var totals = await _exchangeRates.GetConvertedTotalsAsync(companies.Where(c => c.TotalInvestedInitial > 0));
                context.Weights = InvestedCompaniesSummary.GetWeights(totals);
            }
            catch (Exception ex)
            {
                // Sin tipos de cambio no hay peso: la puntuación sigue sin ese +1
                Console.WriteLine($"Noticias: no se pudo calcular el peso de las empresas: {ex.Message}");
            }

            var watchItems = await _context.WatchlistItems.AsNoTracking().Select(w => new { w.Symbol, w.DisplayName }).ToListAsync();
            foreach (var group in watchItems.GroupBy(w => w.Symbol.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                context.WatchNames[group.Key] = group.Select(w => w.DisplayName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? group.Key;
            }

            var catalog = await _context.MarketCompanies.AsNoTracking().Select(m => new { m.Ticker, m.Name }).ToListAsync();
            var ownTickers = companies.Select(c => (c.Ticker ?? string.Empty).Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var excluded = ExcludedCatalogNames(companies.Select(c => c.Name).Concat(context.WatchNames.Values));
            foreach (var entry in catalog)
            {
                if (!ownTickers.Contains(entry.Ticker) && !context.WatchNames.ContainsKey(entry.Ticker) && !IsExcludedCatalogName(entry.Name, excluded))
                {
                    context.CatalogNames[entry.Ticker] = entry.Name;
                }
            }

            context.KnownNames = companies.SelectMany(c => context.CompanyTerms[c.Id])
                .Concat(context.WatchNames.Values)
                .Concat(catalog.SelectMany(m => NewsRules.CompanyTerms(m.Name, null)))
                .Concat(NewsSourceCatalog.Entities.SelectMany(e => e.Aliases.Append(e.Name)))
                .Select(n => " " + NewsRules.Fold(n).Trim() + " ")
                .Where(n => n.Trim().Length >= 3)
                .Distinct()
                .ToList();
            return context;
        }

        /// <summary>
        /// Nombres (sin forma jurídica) que una empresa del catálogo no puede tener para contar como «fuera de tu cartera»:
        /// los de tus empresas y valores de seguimiento (aunque estén con otro ticker) y los de las entidades de noticias
        /// (Goldman Sachs, BlackRock… también cotizan, pero hacen ruido porque se descargan sus noticias)
        /// </summary>
        private static HashSet<string> ExcludedCatalogNames(IEnumerable<string> ownNames) =>
            ownNames.Select(n => NewsRules.CompanyTerms(n, null).FirstOrDefault() ?? n)
                .Concat(NewsSourceCatalog.Entities.SelectMany(e => e.Aliases.Append(e.Name)))
                .Select(n => NewsRules.Fold(n).Trim())
                .Where(n => n.Length >= 3)
                .ToHashSet(StringComparer.Ordinal);

        private static bool IsExcludedCatalogName(string name, HashSet<string> excluded)
        {
            var term = NewsRules.Fold(NewsRules.CompanyTerms(name, null).FirstOrDefault() ?? name).Trim();
            return excluded.Contains(term) || excluded.Any(e => term.StartsWith(e + " ") || e.StartsWith(term + " "));
        }

        /// <summary>
        /// Vistas de las historias con sus medios, entidades, empresas, noticias y puntuación. La puntuación se calcula
        /// aquí con tus empresas y su peso de ahora (cambio del 10/12/2026): no se guarda
        /// </summary>
        private async Task<List<NewsStoryView>> BuildViewsAsync(List<NewsStory> stories, NewsReadContext context)
        {
            if (stories.Count == 0)
            {
                return new List<NewsStoryView>();
            }

            var ids = stories.Select(s => s.Id).ToList();
            var articles = await _context.NewsArticles.AsNoTracking().Where(a => ids.Contains(a.StoryId)).ToListAsync();
            var entities = await _context.NewsStoryEntities.AsNoTracking().Where(e => ids.Contains(e.StoryId)).ToListAsync();
            var links = await _context.NewsStoryCompanies.AsNoTracking().Where(c => ids.Contains(c.StoryId)).ToListAsync();
            var articlesByStory = articles.ToLookup(a => a.StoryId);
            var entitiesByStory = entities.ToLookup(e => e.StoryId);
            var linksByStory = links.ToLookup(c => c.StoryId);

            var result = new List<NewsStoryView>();
            foreach (var story in stories)
            {
                var storyArticles = articlesByStory[story.Id]
                    .Select(a => (Article: a, Weight: NewsSourceCatalog.Find(a.SourceKey)?.Weight ?? NewsRules.OtherPublisherWeight))
                    .OrderByDescending(x => x.Weight)
                    .ThenBy(x => x.Article.PublishedAt)
                    .ToList();
                var entityKeys = entitiesByStory[story.Id].Select(e => e.EntityKey)
                    .Concat(storyArticles.Select(x => x.Article.SourceKey).OfType<string>())
                    .Distinct()
                    .ToList();

                var companyNames = new List<string>();
                var otherNames = new List<string>();
                var catalogSymbols = new List<string>();
                var companyTerms = new List<string>();
                var hasUserCompany = false;
                var heavy = false;
                foreach (var link in linksByStory[story.Id])
                {
                    if (link.CompanyId.HasValue && context.CompanyNames.TryGetValue(link.CompanyId.Value, out var companyName))
                    {
                        companyNames.Add(companyName);
                        companyTerms.AddRange(context.CompanyTerms[link.CompanyId.Value]);
                        hasUserCompany = true;
                        heavy |= context.Weights.TryGetValue(link.CompanyId.Value, out var weight) && weight > NewsRules.HeavyWeightPercent;
                    }
                    else if (!string.IsNullOrEmpty(link.Symbol) && context.WatchNames.TryGetValue(link.Symbol, out var watchName))
                    {
                        companyNames.Add(watchName);
                        companyTerms.Add(watchName);
                        hasUserCompany = true;
                    }
                    else if (!string.IsNullOrEmpty(link.Symbol) && context.CatalogNames.TryGetValue(link.Symbol, out var catalogName))
                    {
                        otherNames.Add(catalogName);
                        companyTerms.AddRange(NewsRules.CompanyTerms(catalogName, null));
                        catalogSymbols.Add(link.Symbol);
                    }
                }

                var media = NewsRules.MediaWeights(storyArticles.Select(x => (x.Article.SourceKey, x.Article.Publisher)));
                var managers = entityKeys.Where(k => NewsSourceCatalog.Find(k)?.Kind == NewsEntityKind.AssetManager).ToList();
                var titles = storyArticles.Select(x => x.Article.Title).ToList();
                var pressRelease = storyArticles.Any(x => NewsRules.IsPressWire(x.Article.Publisher)
                    || companyTerms.Any(term => term.Length >= 3 && NewsRules.Fold(x.Article.Publisher).Contains(NewsRules.Fold(term))));
                var (total, parts) = NewsRules.Score(new NewsScoreInput
                {
                    Media = media,
                    HasUserCompany = hasUserCompany,
                    IsHeavyWeight = heavy,
                    AssetManagers = managers.Count,
                    HasPressRelease = pressRelease && (hasUserCompany || otherNames.Count > 0),
                    HasCentralBank = entityKeys.Any(k => NewsSourceCatalog.Find(k)?.Kind == NewsEntityKind.CentralBank),
                    HasAnalystAction = titles.Any(NewsRules.IsAnalystAction),
                    HasKeywords = titles.Any(NewsRules.HasMarketKeywords)
                });

                result.Add(new NewsStoryView
                {
                    Id = story.Id,
                    StoryDate = story.StoryDate,
                    FirstPublishedAt = story.FirstPublishedAt,
                    Title = story.Title,
                    Url = storyArticles.FirstOrDefault().Article?.Url ?? string.Empty,
                    Summary = NewsRules.UsefulSummary(storyArticles.FirstOrDefault().Article?.Summary, story.Title),
                    Publishers = storyArticles.Select(x => x.Article.Publisher).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    Entities = entityKeys.Select(k => NewsSourceCatalog.Find(k)?.Name).OfType<string>().Distinct().ToList(),
                    Companies = companyNames.Distinct().OrderBy(n => n).ToList(),
                    OtherCompanies = otherNames.Distinct().OrderBy(n => n).ToList(),
                    IsMine = hasUserCompany,
                    CatalogSymbols = catalogSymbols.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    MediaFamilies = media.Keys.ToList(),
                    AssetManagerKeys = managers,
                    Relevance = total,
                    Breakdown = parts,
                    AiScore = story.AiScore,
                    AiSummary = story.AiSummary,
                    AiStale = story.AiStale,
                    Articles = storyArticles.OrderBy(x => x.Article.PublishedAt).Select(x => new NewsArticleView
                    {
                        Publisher = x.Article.Publisher,
                        Title = x.Article.Title,
                        Summary = x.Article.Summary,
                        Url = x.Article.Url,
                        PublishedAt = x.Article.PublishedAt,
                        DateEstimated = x.Article.DateEstimated
                    }).ToList()
                });
            }

            return result;
        }

        /// <summary>
        /// Empresas de /companies, valores de las listas de seguimiento que no son empresas (sin índices ni divisas) y, si
        /// se pide, las empresas del catálogo de mercado que no tienes ni sigues
        /// </summary>
        private async Task<List<NewsCompanyTarget>> LoadTargetsAsync(bool includeCatalog = true)
        {
            var companies = await _context.CompanyDetails.AsNoTracking()
                .Select(c => new { c.Id, c.Name, c.Ticker, c.CountryCode, c.TotalInvestedInitial })
                .ToListAsync();
            var items = await _context.WatchlistItems.AsNoTracking()
                .Select(w => new { w.Symbol, w.DisplayName, w.ResolvedSymbol })
                .ToListAsync();

            var tickers = companies.Select(c => (c.Ticker ?? string.Empty).Trim())
                .Where(t => t.Length > 0)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var targets = companies
                .Where(c => !string.IsNullOrWhiteSpace(c.Name))
                .Select(c => new NewsCompanyTarget
                {
                    CompanyId = c.Id,
                    Name = c.Name.Trim(),
                    Ticker = c.Ticker?.Trim(),
                    CountryCode = c.CountryCode,
                    IsInvested = c.TotalInvestedInitial > 0
                })
                .ToList();

            var watched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in items.GroupBy(i => i.Symbol.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var symbol = group.Key;
                var resolved = group.Select(i => i.ResolvedSymbol).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r))?.Trim();
                watched.Add(symbol);
                if (resolved != null)
                {
                    watched.Add(resolved);
                }

                if (symbol.Length == 0 || symbol.StartsWith('^') || symbol.Contains('=')
                    || tickers.Contains(symbol) || (resolved != null && tickers.Contains(resolved)))
                {
                    continue;
                }

                targets.Add(new NewsCompanyTarget
                {
                    Symbol = symbol,
                    Name = group.Select(i => i.DisplayName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))?.Trim() ?? symbol,
                    Ticker = resolved ?? symbol
                });
            }

            if (includeCatalog)
            {
                var catalog = await _context.MarketCompanies.AsNoTracking()
                    .Select(m => new { m.Ticker, m.Name, m.CountryCode })
                    .ToListAsync();
                var excluded = ExcludedCatalogNames(targets.Select(t => t.Name));
                targets.AddRange(catalog
                    .Where(m => !tickers.Contains(m.Ticker) && !watched.Contains(m.Ticker) && !IsExcludedCatalogName(m.Name, excluded))
                    .Select(m => new NewsCompanyTarget { Symbol = m.Ticker, Name = m.Name, Ticker = m.Ticker, CountryCode = m.CountryCode, IsCatalog = true }));
            }

            // Los términos se calculan al crear el detector; aquí se rellenan para elegir la búsqueda por nombre
            foreach (var target in targets.Where(t => !t.IsCatalog))
            {
                target.Terms = NewsRules.CompanyTerms(target.Name, target.Ticker);
            }

            return targets;
        }

        // ================================================================== IA (RF-9)

        public Task<NewsAiEstimate> EstimateAiAsync(DateTime day) =>
            _gate.RunAsync(async () =>
            {
                var items = (await LoadAiCandidatesAsync(day)).Items;
                return new NewsAiEstimate { Stories = items.Count, EstimatedTokens = NewsAiScorer.EstimateTokens(items) };
            });

        public async Task<AppSettingResult> ScoreDayWithAiAsync(DateTime day, CancellationToken cancellationToken = default)
        {
            var status = await GetStatusAsync();
            if (!status.CanUseAi)
            {
                return AppSettingResult.Fail("La puntuación con IA está desactivada o no hay clave de Claude.");
            }

            var (items, storyIds) = await _gate.RunAsync(() => LoadAiCandidatesAsync(day), cancellationToken);
            if (items.Count == 0)
            {
                return AppSettingResult.Fail("No hay noticias de ese día para puntuar.");
            }

            // La llamada a la IA va fuera de la BD
            var result = await _aiScorer.ScoreAsync(items, cancellationToken);
            if (!result.Success)
            {
                return AppSettingResult.Fail(result.ErrorMessage ?? "No se pudieron puntuar las noticias con IA.");
            }

            return await _gate.RunAsync(async () =>
            {
                try
                {
                    var ids = result.Scores.Select(s => storyIds[s.Number]).ToList();
                    var stories = await _context.NewsStories.Where(s => ids.Contains(s.Id)).ToListAsync();
                    foreach (var score in result.Scores)
                    {
                        var story = stories.FirstOrDefault(s => s.Id == storyIds[score.Number]);
                        if (story == null)
                        {
                            continue;
                        }

                        story.AiScore = score.Score;
                        story.AiSummary = string.IsNullOrWhiteSpace(score.Summary) ? null : score.Summary;
                        story.AiScoredAt = DateTime.Now;
                        story.AiStale = false;
                        story.UpdatedAt = DateTime.Now;
                    }

                    await _context.SaveChangesAsync();
                    DetachNews();
                    return AppSettingResult.Ok();
                }
                catch (Exception ex)
                {
                    DiscardPendingChanges();
                    DetachNews();
                    Console.WriteLine($"Error al guardar la puntuación de la IA: {ex.Message}");
                    return AppSettingResult.Fail("No se pudo guardar la puntuación de la IA.");
                }
            }, CancellationToken.None);
        }

        /// <summary>Las historias del día de más relevancia por reglas (máximo 100), numeradas para la IA</summary>
        private async Task<(List<NewsAiItem> Items, Dictionary<int, int> StoryIds)> LoadAiCandidatesAsync(DateTime day)
        {
            var date = day.Date;
            var stories = await _context.NewsStories.AsNoTracking().Where(s => s.StoryDate == date).ToListAsync();
            var views = Order(await BuildViewsAsync(stories, await LoadReadContextAsync()), false).Take(MaxAiStories).ToList();
            var items = new List<NewsAiItem>();
            var ids = new Dictionary<int, int>();
            for (var index = 0; index < views.Count; index++)
            {
                var number = index + 1;
                items.Add(new NewsAiItem(number, views[index].Title, string.Join(", ", views[index].Publishers.Take(5))));
                ids[number] = views[index].Id;
            }

            return (items, ids);
        }

        // ================================================================== AppSettings y contexto

        private async Task<Dictionary<string, string>> LoadSettingsAsync()
        {
            var rows = await _context.AppSettings.AsNoTracking()
                .Where(s => s.Key.StartsWith("News."))
                .Select(s => new { s.Key, s.TextValue })
                .ToListAsync();
            return rows.Where(r => r.TextValue != null).ToDictionary(r => r.Key, r => r.TextValue!);
        }

        private async Task SetSettingAsync(string key, string value)
        {
            var row = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
            if (row == null)
            {
                _context.AppSettings.Add(new AppSetting { Key = key, TextValue = value, UpdatedAt = DateTime.Now });
            }
            else if (row.TextValue != value)
            {
                row.TextValue = value;
                row.UpdatedAt = DateTime.Now;
            }
        }

        private static DateTime? ParseDate(string? text) =>
            DateTime.TryParse(text, Inv, DateTimeStyles.RoundtripKind, out var date) ? date : null;

        private static bool IsNewsEntity(object entity) =>
            entity is NewsStory or NewsArticle or NewsStoryEntity or NewsStoryCompany
            || (entity is AppSetting setting && setting.Key.StartsWith("News."));

        /// <summary>Tras un error, suelta solo los cambios pendientes de las noticias (el contexto es compartido)</summary>
        private void DiscardPendingChanges()
        {
            foreach (var entry in _context.ChangeTracker.Entries().ToList())
            {
                if (!IsNewsEntity(entry.Entity))
                {
                    continue;
                }

                if (entry.State == EntityState.Added)
                {
                    entry.State = EntityState.Detached;
                }
                else if (entry.State is EntityState.Modified or EntityState.Deleted)
                {
                    entry.CurrentValues.SetValues(entry.OriginalValues);
                    entry.State = EntityState.Unchanged;
                }
            }
        }

        /// <summary>Deja de seguir las noticias ya guardadas, para que el contexto compartido no crezca con cada descarga</summary>
        private void DetachNews()
        {
            foreach (var entry in _context.ChangeTracker.Entries().ToList())
            {
                if (entry.Entity is NewsStory or NewsArticle or NewsStoryEntity or NewsStoryCompany && entry.State == EntityState.Unchanged)
                {
                    entry.State = EntityState.Detached;
                }
            }
        }
    }
}
