using Microsoft.EntityFrameworkCore;
using FINANCEAPP.Data;
using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IWatchlistService"/> (SPEC-01-13). Usa el mismo contexto que el resto de la app:
    /// las páginas no deben llamar a dos métodos a la vez (Inicio espera a cargar el patrimonio antes de descargar).
    /// </summary>
    public class WatchlistService : IWatchlistService
    {
        private const string HomeTabKey = "Watchlists.HomeTab";
        private const int MaxErrorLength = 200;
        private const int MaxSuggestions = 15;

        private readonly AppDbContext _context;
        private readonly IStockPriceService _stockPriceService;
        private readonly IMarketCatalogService _marketCatalogService;
        private readonly DbAccessGate _gate;

        public WatchlistService(AppDbContext context, IStockPriceService stockPriceService, IMarketCatalogService marketCatalogService,
            DbAccessGate gate)
        {
            _context = context;
            _stockPriceService = stockPriceService;
            _marketCatalogService = marketCatalogService;
            _gate = gate;
        }

        public async Task<List<Watchlist>> GetListsAsync(bool onlyHome = false)
        {
            var listQuery = _context.Watchlists.AsNoTracking();
            if (onlyHome)
            {
                listQuery = listQuery.Where(w => w.ShowOnHome);
            }

            var lists = await listQuery.OrderBy(w => w.SortOrder).ThenBy(w => w.Id).ToListAsync();
            if (lists.Count == 0)
            {
                return lists;
            }

            var listIds = lists.Select(w => w.Id).ToList();
            var items = await _context.WatchlistItems
                .AsNoTracking()
                .Where(i => listIds.Contains(i.WatchlistId))
                .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
                .ToListAsync();

            await ResolveNamesAsync(items);

            foreach (var list in lists)
            {
                list.Items = items.Where(i => i.WatchlistId == list.Id).ToList();
            }

            return lists;
        }

        public async Task<WatchlistResult> SaveListAsync(int? id, string name, bool showOnHome)
        {
            var cleanName = (name ?? string.Empty).Trim();
            if (cleanName.Length == 0)
            {
                return WatchlistResult.Fail("El nombre de la lista es obligatorio.");
            }

            if (cleanName.Length > WatchlistRules.MaxListNameLength)
            {
                return WatchlistResult.Fail($"El nombre no puede superar los {WatchlistRules.MaxListNameLength} caracteres.");
            }

            // Nombre único sin distinguir mayúsculas ni espacios al principio o al final (se compara en memoria: son pocas)
            var key = WatchlistRules.NameKey(cleanName);
            var others = await _context.Watchlists.AsNoTracking()
                .Where(w => !id.HasValue || w.Id != id.Value)
                .Select(w => w.Name)
                .ToListAsync();
            if (others.Any(n => WatchlistRules.NameKey(n) == key))
            {
                return WatchlistResult.Fail($"Ya hay una lista llamada «{cleanName}».");
            }

            try
            {
                if (id.HasValue)
                {
                    var list = await _context.Watchlists.FirstOrDefaultAsync(w => w.Id == id.Value);
                    if (list == null)
                    {
                        return WatchlistResult.Fail("La lista ya no existe.");
                    }

                    list.Name = cleanName;
                    list.ShowOnHome = showOnHome;
                    list.UpdatedAt = DateTime.Now;
                    await _context.SaveChangesAsync();
                    return WatchlistResult.Ok(list.Id);
                }

                if (others.Count >= WatchlistRules.MaxLists)
                {
                    return WatchlistResult.Fail($"Solo se pueden tener {WatchlistRules.MaxLists} listas de seguimiento.");
                }

                var maxOrder = await _context.Watchlists.Select(w => (int?)w.SortOrder).MaxAsync() ?? -1;
                var created = new Watchlist
                {
                    Name = cleanName,
                    ShowOnHome = showOnHome,
                    SortOrder = maxOrder + 1,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                _context.Watchlists.Add(created);
                await _context.SaveChangesAsync();
                return WatchlistResult.Ok(created.Id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al guardar la lista de seguimiento: {ex.Message}");
                DiscardPendingWatchlistChanges();
                return WatchlistResult.Fail("No se pudo guardar la lista.");
            }
        }

        public async Task<WatchlistResult> DeleteListAsync(int id)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var list = await _context.Watchlists.FirstOrDefaultAsync(w => w.Id == id);
                if (list == null)
                {
                    return WatchlistResult.Fail("La lista ya no existe.");
                }

                var items = await _context.WatchlistItems.Where(i => i.WatchlistId == id).ToListAsync();
                _context.WatchlistItems.RemoveRange(items);
                _context.Watchlists.Remove(list);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return WatchlistResult.Ok(id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al borrar la lista de seguimiento: {ex.Message}");
                await transaction.RollbackAsync();
                DiscardPendingWatchlistChanges();
                return WatchlistResult.Fail("No se pudo borrar la lista.");
            }
        }

        public async Task<WatchlistResult> MoveListAsync(int id, bool up)
        {
            try
            {
                var lists = await _context.Watchlists.OrderBy(w => w.SortOrder).ThenBy(w => w.Id).ToListAsync();
                if (!Swap(lists, lists.FindIndex(w => w.Id == id), up, (w, order) => w.SortOrder = order))
                {
                    return WatchlistResult.Ok(id);
                }

                await _context.SaveChangesAsync();
                return WatchlistResult.Ok(id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al ordenar las listas de seguimiento: {ex.Message}");
                DiscardPendingWatchlistChanges();
                return WatchlistResult.Fail("No se pudo cambiar el orden.");
            }
        }

        public async Task<WatchlistResult> SaveItemAsync(WatchlistItemInput input)
        {
            var symbol = WatchlistRules.NormalizeSymbol(input.Symbol);
            if (symbol.Length == 0)
            {
                return WatchlistResult.Fail("El símbolo es obligatorio.");
            }

            if (symbol.Length > WatchlistRules.MaxSymbolLength)
            {
                return WatchlistResult.Fail($"El símbolo no puede superar los {WatchlistRules.MaxSymbolLength} caracteres.");
            }

            var displayName = string.IsNullOrWhiteSpace(input.DisplayName) ? null : input.DisplayName.Trim();
            if (displayName != null && displayName.Length > WatchlistRules.MaxDisplayNameLength)
            {
                return WatchlistResult.Fail($"El nombre no puede superar los {WatchlistRules.MaxDisplayNameLength} caracteres.");
            }

            // Objetivo: precio mayor que 0 con dirección, o nada
            string? direction = null;
            if (input.TargetPrice.HasValue)
            {
                if (input.TargetPrice.Value <= 0)
                {
                    return WatchlistResult.Fail("El precio objetivo debe ser mayor que 0.");
                }

                if (decimal.Round(input.TargetPrice.Value, 4) != input.TargetPrice.Value)
                {
                    return WatchlistResult.Fail("El precio objetivo admite como mucho 4 decimales.");
                }

                if (!WatchlistRules.IsValidDirection(input.TargetDirection))
                {
                    return WatchlistResult.Fail("Indica si el objetivo es por encima o por debajo del precio.");
                }

                direction = input.TargetDirection;
            }

            if (!await _context.Watchlists.AnyAsync(w => w.Id == input.WatchlistId))
            {
                return WatchlistResult.Fail("La lista ya no existe.");
            }

            var duplicated = await _context.WatchlistItems.AnyAsync(i =>
                i.WatchlistId == input.WatchlistId && i.Symbol == symbol && (!input.Id.HasValue || i.Id != input.Id.Value));
            if (duplicated)
            {
                return WatchlistResult.Fail($"El símbolo {symbol} ya está en esta lista.");
            }

            try
            {
                WatchlistItem item;
                bool symbolChanged;
                if (input.Id.HasValue)
                {
                    var existing = await _context.WatchlistItems.FirstOrDefaultAsync(i => i.Id == input.Id.Value);
                    if (existing == null)
                    {
                        return WatchlistResult.Fail("El valor ya no existe.");
                    }

                    item = existing;
                    symbolChanged = item.Symbol != symbol;
                }
                else
                {
                    var count = await _context.WatchlistItems.CountAsync(i => i.WatchlistId == input.WatchlistId);
                    if (count >= WatchlistRules.MaxItemsPerList)
                    {
                        return WatchlistResult.Fail($"Una lista admite como mucho {WatchlistRules.MaxItemsPerList} valores.");
                    }

                    var maxOrder = await _context.WatchlistItems
                        .Where(i => i.WatchlistId == input.WatchlistId)
                        .Select(i => (int?)i.SortOrder)
                        .MaxAsync() ?? -1;
                    item = new WatchlistItem
                    {
                        WatchlistId = input.WatchlistId,
                        SortOrder = maxOrder + 1,
                        CreatedAt = DateTime.Now
                    };
                    _context.WatchlistItems.Add(item);
                    symbolChanged = true;
                }

                item.Symbol = symbol;
                item.DisplayName = displayName;
                item.TargetPrice = input.TargetPrice;
                item.TargetDirection = direction;
                item.UpdatedAt = DateTime.Now;

                // Otro símbolo es otro valor: la cotización guardada ya no le corresponde
                if (symbolChanged)
                {
                    item.ResolvedSymbol = null;
                    item.LastPrice = null;
                    item.PreviousClose = null;
                    item.QuoteCurrency = null;
                    item.PriceTime = null;
                    item.LastAttemptAt = null;
                    item.LastError = null;
                }

                await _context.SaveChangesAsync();
                return WatchlistResult.Ok(item.Id, symbolChanged);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al guardar el valor de la lista de seguimiento: {ex.Message}");
                DiscardPendingWatchlistChanges();
                return WatchlistResult.Fail("No se pudo guardar el valor.");
            }
        }

        public async Task<WatchlistResult> DeleteItemAsync(int id)
        {
            try
            {
                var item = await _context.WatchlistItems.FirstOrDefaultAsync(i => i.Id == id);
                if (item == null)
                {
                    return WatchlistResult.Fail("El valor ya no existe.");
                }

                _context.WatchlistItems.Remove(item);
                await _context.SaveChangesAsync();
                return WatchlistResult.Ok(id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al borrar el valor de la lista de seguimiento: {ex.Message}");
                DiscardPendingWatchlistChanges();
                return WatchlistResult.Fail("No se pudo borrar el valor.");
            }
        }

        public async Task<WatchlistResult> MoveItemAsync(int id, bool up)
        {
            try
            {
                var listId = await _context.WatchlistItems.Where(i => i.Id == id).Select(i => (int?)i.WatchlistId).FirstOrDefaultAsync();
                if (!listId.HasValue)
                {
                    return WatchlistResult.Fail("El valor ya no existe.");
                }

                var items = await _context.WatchlistItems
                    .Where(i => i.WatchlistId == listId.Value)
                    .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
                    .ToListAsync();
                if (Swap(items, items.FindIndex(i => i.Id == id), up, (i, order) => i.SortOrder = order))
                {
                    await _context.SaveChangesAsync();
                }

                return WatchlistResult.Ok(id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al ordenar los valores de la lista de seguimiento: {ex.Message}");
                DiscardPendingWatchlistChanges();
                return WatchlistResult.Fail("No se pudo cambiar el orden.");
            }
        }

        public async Task<List<WatchlistSymbolSuggestion>> SearchSymbolsAsync(string text)
        {
            var term = (text ?? string.Empty).Trim();
            var result = new List<WatchlistSymbolSuggestion>();
            if (term.Length == 0)
            {
                return result;
            }

            var pattern = $"%{term}%";
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddRange(IEnumerable<(string Symbol, string Name)> rows, string source)
            {
                foreach (var (symbol, name) in rows)
                {
                    if (result.Count >= MaxSuggestions)
                    {
                        return;
                    }

                    if (!string.IsNullOrWhiteSpace(symbol) && seen.Add(symbol.Trim()))
                    {
                        result.Add(new WatchlistSymbolSuggestion { Symbol = symbol.Trim().ToUpperInvariant(), Name = name, Source = source });
                    }
                }
            }

            var companies = await _context.CompanyDetails.AsNoTracking()
                .Where(c => EF.Functions.Like(c.Ticker, pattern) || EF.Functions.Like(c.Name, pattern))
                .OrderBy(c => c.Name)
                .Select(c => new { c.Ticker, c.Name })
                .Take(MaxSuggestions)
                .ToListAsync();
            AddRange(companies.Select(c => (c.Ticker, c.Name)), "Empresa");

            var catalog = await _marketCatalogService.SearchAsync(term, MaxSuggestions);
            AddRange(catalog.Select(c => (c.Ticker, c.Name)), "Catálogo");

            var indices = await _context.BenchmarkIndices.AsNoTracking()
                .Where(b => EF.Functions.Like(b.Symbol, pattern) || EF.Functions.Like(b.Name, pattern))
                .OrderBy(b => b.Name)
                .Select(b => new { b.Symbol, b.Name })
                .Take(MaxSuggestions)
                .ToListAsync();
            AddRange(indices.Select(b => (b.Symbol, b.Name)), "Índice");

            return result;
        }

        public async Task<WatchlistRefreshSummary> RefreshQuotesAsync(IEnumerable<int> itemIds, bool force,
            IProgress<WatchlistRefreshProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            var summary = new WatchlistRefreshSummary();
            var ids = itemIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return summary;
            }

            // Lecturas y guardados por la puerta de Inicio, que comparte el contexto con política monetaria (SPEC-24-01)
            var rows = await _gate.RunAsync(() => _context.WatchlistItems.AsNoTracking()
                .Where(i => ids.Contains(i.Id))
                .Select(i => new { i.Id, i.Symbol, i.ResolvedSymbol, i.LastAttemptAt })
                .ToListAsync());

            // Un símbolo repetido en varias listas se descarga una vez; sin «force», se salta si se intentó hace poco
            var limit = DateTime.Now - WatchlistRules.MinRefreshInterval;
            var groups = rows
                .GroupBy(r => r.Symbol)
                .Where(g => force || g.Any(r => !r.LastAttemptAt.HasValue || r.LastAttemptAt.Value < limit))
                .Select(g => new
                {
                    Symbol = g.Key,
                    Resolved = g.Select(r => r.ResolvedSymbol).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)),
                    Ids = g.Select(r => r.Id).ToList()
                })
                .ToList();

            for (var index = 0; index < groups.Count; index++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    summary.Cancelled = true;
                    break;
                }

                var group = groups[index];
                progress?.Report(new WatchlistRefreshProgress { Done = index, Total = groups.Count, Symbol = group.Symbol });

                // Descarga fuera de la BD (el contexto queda libre mientras se espera a Yahoo)
                StockQuote? quote = null;
                string? error = null;
                try
                {
                    quote = await _stockPriceService.GetQuoteAsync(group.Resolved ?? group.Symbol);

                    // Un símbolo resuelto que ya no responde: se vuelve a probar el escrito por el usuario
                    if (quote == null && group.Resolved != null && group.Resolved != group.Symbol)
                    {
                        quote = await _stockPriceService.GetQuoteAsync(group.Symbol);
                    }
                }
                catch (Exception ex)
                {
                    error = $"No se pudo consultar Yahoo: {ex.Message}";
                }

                if (quote == null && error == null)
                {
                    error = "No se ha encontrado cotización para este símbolo (o no hay conexión).";
                }

                summary.Attempted++;
                if (quote != null)
                {
                    summary.Updated++;
                }
                else
                {
                    summary.Failed++;
                }

                // El guardado siempre termina, aunque se haya cancelado mientras se esperaba a Yahoo
                await _gate.RunAsync(async () =>
                {
                    try
                    {
                        var tracked = await _context.WatchlistItems.Where(i => group.Ids.Contains(i.Id)).ToListAsync(CancellationToken.None);
                        var now = DateTime.Now;
                        foreach (var item in tracked)
                        {
                            item.LastAttemptAt = now;
                            if (quote != null)
                            {
                                item.LastPrice = decimal.Round(quote.Price, 4);
                                item.PreviousClose = quote.PreviousClose.HasValue ? decimal.Round(quote.PreviousClose.Value, 4) : null;
                                item.QuoteCurrency = string.IsNullOrWhiteSpace(quote.Currency) ? null : Truncate(quote.Currency.Trim(), 10);
                                item.PriceTime = quote.PriceTime ?? now;
                                item.ResolvedSymbol = string.IsNullOrWhiteSpace(quote.Symbol) ? null : Truncate(quote.Symbol.Trim().ToUpperInvariant(), WatchlistRules.MaxSymbolLength);
                                item.LastError = null;
                            }
                            else
                            {
                                // Se conserva el último precio guardado
                                item.LastError = Truncate(error!, MaxErrorLength);
                            }
                        }

                        await _context.SaveChangesAsync(CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error al guardar la cotización de {group.Symbol}: {ex.Message}");
                        DiscardPendingWatchlistChanges();
                    }
                });
            }

            if (!summary.Cancelled)
            {
                progress?.Report(new WatchlistRefreshProgress { Done = groups.Count, Total = groups.Count });
            }

            return summary;
        }

        public async Task<int?> GetHomeTabAsync()
        {
            try
            {
                var value = await _context.AppSettings.AsNoTracking()
                    .Where(s => s.Key == HomeTabKey)
                    .Select(s => s.TextValue)
                    .FirstOrDefaultAsync();
                return int.TryParse(value, out var id) ? id : null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al leer la pestaña de listas de Inicio: {ex.Message}");
                return null;
            }
        }

        public async Task SaveHomeTabAsync(int watchlistId)
        {
            try
            {
                var row = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == HomeTabKey);
                var value = watchlistId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (row == null)
                {
                    _context.AppSettings.Add(new AppSetting { Key = HomeTabKey, TextValue = value, UpdatedAt = DateTime.Now });
                }
                else if (row.TextValue != value)
                {
                    row.TextValue = value;
                    row.UpdatedAt = DateTime.Now;
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Recordar la pestaña es una comodidad: si falla, no se avisa
                Console.WriteLine($"Error al guardar la pestaña de listas de Inicio: {ex.Message}");
            }
        }

        /// <summary>
        /// Nombre a mostrar (nombre propio, empresa, catálogo, índice o el símbolo) y empresa propia de cada valor,
        /// con una consulta por tabla para todos los símbolos.
        /// </summary>
        private async Task ResolveNamesAsync(List<WatchlistItem> items)
        {
            if (items.Count == 0)
            {
                return;
            }

            var keys = items
                .SelectMany(i => new[] { i.Symbol, i.ResolvedSymbol })
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s!.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();

            var companies = await _context.CompanyDetails.AsNoTracking()
                .Where(c => keys.Contains(c.Ticker.ToUpper()))
                .Select(c => new { c.Id, c.Ticker, c.Name })
                .ToListAsync();
            var catalog = await _context.MarketCompanies.AsNoTracking()
                .Where(m => keys.Contains(m.Ticker.ToUpper()))
                .Select(m => new { m.Ticker, m.Name })
                .ToListAsync();
            var indices = await _context.BenchmarkIndices.AsNoTracking()
                .Where(b => keys.Contains(b.Symbol.ToUpper()))
                .Select(b => new { b.Symbol, b.Name })
                .ToListAsync();

            foreach (var item in items)
            {
                var itemKeys = new[] { item.Symbol, item.ResolvedSymbol }
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s!.Trim().ToUpperInvariant())
                    .ToList();

                var company = companies.FirstOrDefault(c => itemKeys.Contains(c.Ticker.Trim().ToUpperInvariant()));
                item.OwnCompanyId = company?.Id;

                item.ResolvedName = !string.IsNullOrWhiteSpace(item.DisplayName)
                    ? item.DisplayName!
                    : company?.Name
                        ?? catalog.FirstOrDefault(m => itemKeys.Contains(m.Ticker.Trim().ToUpperInvariant()))?.Name
                        ?? indices.FirstOrDefault(b => itemKeys.Contains(b.Symbol.Trim().ToUpperInvariant()))?.Name
                        ?? item.Symbol;
            }
        }

        /// <summary>Intercambia el orden de un elemento con su vecino, renumerando todos (0, 1, 2…). Devuelve si cambió algo.</summary>
        private static bool Swap<T>(List<T> rows, int index, bool up, Action<T, int> setOrder)
        {
            var target = up ? index - 1 : index + 1;
            if (index < 0 || target < 0 || target >= rows.Count)
            {
                return false;
            }

            (rows[index], rows[target]) = (rows[target], rows[index]);
            for (var i = 0; i < rows.Count; i++)
            {
                setOrder(rows[i], i);
            }

            return true;
        }

        /// <summary>
        /// Tras un error, deshace solo los cambios pendientes de listas y valores (no limpia el contexto entero, que
        /// comparte el resto de la app)
        /// </summary>
        private void DiscardPendingWatchlistChanges()
        {
            foreach (var entry in _context.ChangeTracker.Entries()
                         .Where(e => (e.Entity is Watchlist || e.Entity is WatchlistItem) && e.State != EntityState.Unchanged)
                         .ToList())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.State = EntityState.Detached;
                }
                else
                {
                    entry.CurrentValues.SetValues(entry.OriginalValues);
                    entry.State = EntityState.Unchanged;
                }
            }
        }

        private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
    }
}
