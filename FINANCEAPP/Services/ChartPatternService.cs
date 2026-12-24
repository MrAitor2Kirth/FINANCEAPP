using System.Globalization;
using System.Text.Json.Nodes;
using FINANCEAPP.Data;
using FINANCEAPP.Models;
using Microsoft.EntityFrameworkCore;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Patrones del gráfico y señales simuladas (SPEC-25-02). Los cálculos están en <see cref="PatternMatcher"/>; aquí se leen
    /// y guardan datos. Cada método público pasa por <see cref="DbAccessGate"/> y no llama a otro método público.
    /// </summary>
    public class ChartPatternService : IChartPatternService
    {
        private readonly AppDbContext _context;
        private readonly DbAccessGate _gate;
        private readonly IPriceHistoryService _priceHistory;
        private readonly IExchangeRateService _exchangeRates;
        private readonly ICountryService _countries;

        public ChartPatternService(AppDbContext context, DbAccessGate gate, IPriceHistoryService priceHistory,
            IExchangeRateService exchangeRates, ICountryService countries)
        {
            _context = context;
            _gate = gate;
            _priceHistory = priceHistory;
            _exchangeRates = exchangeRates;
            _countries = countries;
        }

        /// <summary>Un valor vigilado: empresa o símbolo de las listas (RF-6)</summary>
        private sealed class WatchedValue
        {
            public ChartSeriesRef Series { get; init; } = ChartSeriesRef.ForCompany(0, string.Empty);
            public int? CompanyId { get; init; }
            public int? TrackedSymbolId { get; init; }
            public string Symbol { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;
            public string Currency { get; init; } = CurrencyFormatter.DefaultCurrency;
        }

        // ---------------------------------------------------------------- Patrones

        public Task<List<PatternListItem>> GetPatternsAsync() => _gate.RunAsync(async () =>
        {
            var patterns = await _context.ChartPatterns.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
            var points = await _context.ChartPatternPoints.AsNoTracking().OrderBy(p => p.Position).ToListAsync();
            var signals = await _context.PatternSignals.AsNoTracking().ToListAsync();
            var baseCurrency = CurrencyFormatter.Normalize((await _countries.GetBaseCurrencyAsync()).CurrencyCode);
            var rates = new Dictionary<string, decimal?>();

            var result = new List<PatternListItem>();
            foreach (var pattern in patterns)
            {
                var closes = points.Where(p => p.ChartPatternId == pattern.Id).Select(p => p.Close).ToList();
                var own = signals.Where(s => s.ChartPatternId == pattern.Id).ToList();
                var closed = own.Where(s => s.Status == ChartPatternRules.Closed).ToList();
                var imagePath = string.IsNullOrWhiteSpace(pattern.CaptureFolder) ? null : Path.Combine(pattern.CaptureFolder, PriceDatasetService.ImageFile);

                var item = new PatternListItem
                {
                    Pattern = pattern,
                    Polyline = PatternMatcher.Polyline(closes),
                    ImagePath = imagePath,
                    HasImage = imagePath != null && File.Exists(imagePath),
                    OpenSignals = own.Count(s => s.Status == ChartPatternRules.Open),
                    ClosedSignals = closed.Count,
                    HitRatePct = closed.Count > 0 ? Math.Round(closed.Count(s => s.ResultAmount > 0) * 100m / closed.Count, 1) : null,
                    AverageResultPct = closed.Count > 0 ? Math.Round(closed.Average(s => s.ResultPct), 2) : null,
                    BaseCurrency = baseCurrency
                };

                // Suma convertida a la divisa base con el tipo actual (D18)
                foreach (var group in closed.GroupBy(s => CurrencyFormatter.Normalize(s.Currency)))
                {
                    var sum = group.Sum(s => s.ResultAmount);
                    if (group.Key == baseCurrency)
                    {
                        item.TotalConverted += sum;
                        continue;
                    }
                    if (!rates.TryGetValue(group.Key, out var rate))
                    {
                        rate = (await _exchangeRates.GetCurrentRateAsync(group.Key))?.Rate;
                        rates[group.Key] = rate;
                    }
                    if (rate is decimal r && r > 0)
                    {
                        item.TotalConverted += ExchangeRateService.Convert(sum, r);
                        item.IsApproximate = true;
                    }
                    else
                    {
                        item.Unconverted[group.Key] = sum;
                    }
                }

                if (pattern.RelativeVolume == null)
                {
                    item.SkippedFilters.Add("volumen (sin 20 velas anteriores)");
                }
                if (pattern.Volatility20 == null)
                {
                    item.SkippedFilters.Add("volatilidad (sin datos)");
                }
                result.Add(item);
            }
            return result;
        });

        public Task<PatternCaptureCheck> InspectCaptureAsync(string captureFolder) => _gate.RunAsync(async () =>
        {
            var check = ReadCapture(captureFolder, out _);
            if (check.CanUse)
            {
                check.ExistingPatternName = await FindPatternNameAsync(captureFolder);
                var baseName = $"{check.Ticker} {ChartPatternRules.GranularityName(check.Granularity).ToLowerInvariant()} {check.From:dd/MM/yyyy}";
                check.SuggestedName = await UniqueNameAsync(baseName.Length > 70 ? baseName[..70] : baseName);
            }
            return check;
        });

        public Task<PatternResult> CreateFromCaptureAsync(string captureFolder, ChartPattern settings) => _gate.RunAsync(async () =>
        {
            if (AppPlatform.IsAndroid)
            {
                return PatternResult.Fail("En el móvil no se crean patrones: hazlo en el PC.");
            }

            var check = ReadCapture(captureFolder, out var capture);
            if (!check.CanUse)
            {
                return PatternResult.Fail(check.Error ?? "La captura no se puede usar como patrón.");
            }

            var error = ValidateSettings(settings) ?? await NameErrorAsync(settings.Name, null);
            if (error != null)
            {
                return PatternResult.Fail(error);
            }

            // Velas, volumen relativo y volatilidad del histórico guardado de la empresa, si está (las mismas cifras que al
            // buscar); si no, las de la captura, sin volumen relativo
            var ticker = check.Ticker.Trim().ToUpper();
            var company = await _context.CompanyDetails.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Ticker.Trim().ToUpper() == ticker);
            var points = capture.Points;
            decimal? relativeVolume = null;
            decimal? volatility = capture.LastVolatility;
            if (company != null)
            {
                var granularity = ChartPatternRules.ToGranularity(check.Granularity);
                var history = await _priceHistory.GetCachedSeriesHistoryAsync(ChartSeriesRef.ForCompany(company.Id, company.Ticker), granularity);
                var first = history.Points.FindIndex(p => p.Date.Date == points[0].Date.Date);
                if (first >= 0 && first + points.Count <= history.Points.Count
                    && history.Points[first + points.Count - 1].Date.Date == points[^1].Date.Date)
                {
                    var series = PatternMatcher.Prepare(history.Points, granularity);
                    relativeVolume = PatternMatcher.RelativeVolume(series, first, first + points.Count - 1);
                    volatility = PatternMatcher.Volatility(series, first + points.Count - 1) ?? volatility;
                    for (int i = 0; i < points.Count; i++)
                    {
                        var source = history.Points[first + i];
                        points[i].Open = source.Open;
                        points[i].High = source.High;
                        points[i].Low = source.Low;
                        points[i].Close = source.Close;
                        points[i].Volume = source.Volume;
                        points[i].TradedValue = PriceStatsCalculator.TradedValueOf(source);
                    }
                }
            }

            var now = DateTime.Now;
            var pattern = new ChartPattern
            {
                Name = settings.Name.Trim(),
                Direction = settings.Direction,
                Granularity = check.Granularity,
                SourceCompanyId = company?.Id,
                SourceSymbol = check.Ticker,
                SourceName = company?.Name ?? check.CompanyName,
                CaptureFolder = captureFolder,
                FromDate = points[0].Date,
                ToDate = points[^1].Date,
                Candles = points.Count,
                Amount = Math.Round(settings.Amount, 2),
                Commission = Math.Round(settings.Commission, 2),
                TargetPct = settings.TargetPct,
                StopPct = settings.StopPct,
                MaxCandles = settings.MaxCandles,
                VolumeFactor = settings.VolumeFactor,
                VolatilityFactor = settings.VolatilityFactor,
                SegmentMarginPts = settings.SegmentMarginPts,
                Threshold = null,
                RelativeVolume = relativeVolume,
                Volatility20 = volatility,
                CreatedAt = now,
                UpdatedAt = now
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            _context.ChartPatterns.Add(pattern);
            await _context.SaveChangesAsync();
            for (int i = 0; i < points.Count; i++)
            {
                points[i].ChartPatternId = pattern.Id;
                points[i].Position = i;
                _context.ChartPatternPoints.Add(points[i]);
            }
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            Detach(points);
            Detach(new object[] { pattern });
            return PatternResult.Ok(pattern.Id);
        });

        public Task<PatternResult> UpdateAsync(ChartPattern edited) => _gate.RunAsync(async () =>
        {
            var pattern = await _context.ChartPatterns.FirstOrDefaultAsync(p => p.Id == edited.Id);
            if (pattern == null)
            {
                return PatternResult.Fail("El patrón ya no existe.");
            }
            var error = ValidateSettings(edited) ?? await NameErrorAsync(edited.Name, edited.Id);
            if (error == null && edited.Threshold is decimal t && (t < 0 || t > 100))
            {
                error = "El umbral debe estar entre 0 y 100.";
            }
            if (error != null)
            {
                return PatternResult.Fail(error);
            }

            // Las señales ya creadas no cambian (casos límite)
            pattern.Name = edited.Name.Trim();
            pattern.Direction = edited.Direction;
            pattern.Amount = Math.Round(edited.Amount, 2);
            pattern.Commission = Math.Round(edited.Commission, 2);
            pattern.TargetPct = edited.TargetPct;
            pattern.StopPct = edited.StopPct;
            pattern.MaxCandles = edited.MaxCandles;
            pattern.VolumeFactor = edited.VolumeFactor;
            pattern.VolatilityFactor = edited.VolatilityFactor;
            pattern.SegmentMarginPts = edited.SegmentMarginPts;
            var threshold = edited.Threshold.HasValue ? Math.Round(edited.Threshold.Value, 1) : (decimal?)null;
            if (pattern.Threshold != threshold)
            {
                pattern.Threshold = threshold;
                pattern.CalibratedAt = threshold.HasValue ? DateTime.Now : null;
            }
            pattern.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            Detach(new object[] { pattern });
            return PatternResult.Ok(pattern.Id);
        });

        public Task<PatternResult> SetPausedAsync(int patternId, bool paused) => _gate.RunAsync(async () =>
        {
            var pattern = await _context.ChartPatterns.FirstOrDefaultAsync(p => p.Id == patternId);
            if (pattern == null)
            {
                return PatternResult.Fail("El patrón ya no existe.");
            }
            pattern.IsPaused = paused;
            pattern.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            Detach(new object[] { pattern });
            return PatternResult.Ok(patternId);
        });

        public Task<PatternResult> DeleteAsync(int patternId) => _gate.RunAsync(async () =>
        {
            var pattern = await _context.ChartPatterns.FirstOrDefaultAsync(p => p.Id == patternId);
            if (pattern == null)
            {
                return PatternResult.Fail("El patrón ya no existe.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            var points = await _context.ChartPatternPoints.Where(p => p.ChartPatternId == patternId).ToListAsync();
            _context.ChartPatternPoints.RemoveRange(points);

            // Las señales se conservan (D17): las abiertas se cierran a su última vela
            var open = await _context.PatternSignals
                .Where(s => s.ChartPatternId == patternId && s.Status == ChartPatternRules.Open)
                .ToListAsync();
            foreach (var signal in open)
            {
                CloseSignal(signal, ChartPatternRules.ReasonPatternDeleted);
            }

            _context.ChartPatterns.Remove(pattern);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            Detach(open);
            return PatternResult.Ok();
        });

        // ---------------------------------------------------------------- Calibración y búsqueda

        public Task<PatternCalibration> CalibrateAsync(int patternId, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
            _gate.RunAsync(async () =>
            {
                var result = new PatternCalibration();
                if (AppPlatform.IsAndroid)
                {
                    result.Error = "En el móvil no se calibran patrones: hazlo en el PC.";
                    return result;
                }

                var pattern = await _context.ChartPatterns.AsNoTracking().FirstOrDefaultAsync(p => p.Id == patternId);
                if (pattern == null)
                {
                    result.Error = "El patrón ya no existe.";
                    return result;
                }

                var profile = await LoadProfileAsync(pattern);
                result.PatternPolyline = PatternMatcher.Polyline(profile.Closes);
                var granularity = ChartPatternRules.ToGranularity(pattern.Granularity);
                var values = await GetWatchedValuesAsync();
                var candidates = new List<PatternCalibrationItem>();

                for (int i = 0; i < values.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var value = values[i];
                    progress?.Report($"Calibrando: valor {i + 1} de {values.Count} ({value.Name})");
                    var warning = await EnsureHistoryAsync(value, false, cancellationToken);
                    if (warning != null)
                    {
                        result.Warnings.Add(warning);
                    }

                    var points = await LoadClosedAsync(value, pattern.Granularity);
                    if (points.Count < profile.Closes.Count + PatternMatcher.Warmup)
                    {
                        continue;
                    }
                    result.ValuesExamined++;
                    var series = PatternMatcher.Prepare(points, granularity);
                    var isSource = IsSource(pattern, value);
                    foreach (var match in PatternMatcher.BestMatches(profile, series, ChartPatternRules.CalibrationResults,
                                 isSource ? pattern.FromDate : null, isSource ? pattern.ToDate : null))
                    {
                        candidates.Add(new PatternCalibrationItem
                        {
                            ValueName = value.Name,
                            Symbol = value.Symbol,
                            From = points[match.First].Date,
                            To = points[match.Last].Date,
                            Score = match.Score,
                            Polyline = PatternMatcher.Polyline(points.Skip(match.First).Take(match.Last - match.First + 1).Select(p => p.Close).ToList())
                        });
                    }
                }

                result.Items = candidates.OrderByDescending(c => c.Score).Take(ChartPatternRules.CalibrationResults).ToList();
                result.ProposedThreshold = result.Items.Count > 0 ? result.Items[^1].Score : null;
                result.Success = true;
                return result;
            }, cancellationToken);

        public Task<PatternSearchResult> SearchAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
            _gate.RunAsync(async () =>
            {
                var result = new PatternSearchResult();
                var patterns = await _context.ChartPatterns.AsNoTracking()
                    .Where(p => p.Threshold != null && !p.IsPaused)
                    .ToListAsync();
                var profiles = new Dictionary<int, PatternProfile>();
                foreach (var pattern in patterns)
                {
                    profiles[pattern.Id] = await LoadProfileAsync(pattern);
                }

                var openSignals = await _context.PatternSignals.Where(s => s.Status == ChartPatternRules.Open).ToListAsync();
                var values = await GetWatchedValuesAsync();

                // Señales de valores que ya no se vigilan: dejan de avanzar (casos límite)
                foreach (var orphan in openSignals.Where(s => !values.Any(v => SameValue(s, v))).ToList())
                {
                    CloseSignal(orphan, ChartPatternRules.ReasonNoData);
                    result.ClosedSignals++;
                    openSignals.Remove(orphan);
                }
                if (_context.ChangeTracker.HasChanges())
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }

                for (int i = 0; i < values.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var value = values[i];
                    var valueSignals = openSignals.Where(s => SameValue(s, value)).ToList();
                    var granularities = patterns.Select(p => p.Granularity).Concat(valueSignals.Select(s => s.Granularity)).Distinct().ToList();
                    if (granularities.Count == 0)
                    {
                        continue;
                    }

                    progress?.Report($"Buscando patrones: valor {i + 1} de {values.Count} ({value.Name})");
                    var warning = await EnsureHistoryAsync(value, true, cancellationToken);
                    if (warning != null)
                    {
                        result.Warnings.Add(warning);
                    }
                    result.ValuesExamined++;

                    await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                    foreach (var token in granularities)
                    {
                        var points = await LoadClosedAsync(value, token);
                        if (points.Count == 0)
                        {
                            continue;
                        }

                        // Avanzar las señales abiertas con las velas cerradas nuevas (RF-8)
                        foreach (var signal in valueSignals.Where(s => s.Granularity == token && s.Status == ChartPatternRules.Open))
                        {
                            var step = PatternMatcher.Advance(signal, points);
                            ApplyStep(signal, step);
                            if (step.CloseReason != null)
                            {
                                result.ClosedSignals++;
                            }
                        }

                        // Buscar los patrones de esta temporalidad en el tramo más reciente (RF-7)
                        var tokenPatterns = patterns.Where(p => p.Granularity == token).ToList();
                        if (tokenPatterns.Count == 0)
                        {
                            continue;
                        }
                        var series = PatternMatcher.Prepare(points, ChartPatternRules.ToGranularity(token));
                        foreach (var pattern in tokenPatterns)
                        {
                            if (valueSignals.Any(s => s.ChartPatternId == pattern.Id && s.Status == ChartPatternRules.Open))
                            {
                                continue;
                            }
                            var match = PatternMatcher.Evaluate(profiles[pattern.Id], series, points.Count - 1);
                            if (match == null || match.Score < pattern.Threshold!.Value)
                            {
                                continue;
                            }
                            if (IsSource(pattern, value) && PatternMatcher.Overlaps(series, match, pattern.FromDate, pattern.ToDate))
                            {
                                continue;
                            }

                            var entry = points[^1];
                            var signal = new PatternSignal
                            {
                                ChartPatternId = pattern.Id,
                                PatternName = pattern.Name,
                                CompanyId = value.CompanyId,
                                TrackedSymbolId = value.TrackedSymbolId,
                                Symbol = value.Symbol,
                                DisplayName = value.Name,
                                Currency = value.Currency,
                                Granularity = token,
                                Direction = pattern.Direction,
                                SignalDate = entry.Date.Date,
                                Score = match.Score,
                                EntryPrice = entry.Close,
                                Amount = pattern.Amount,
                                Commission = pattern.Commission,
                                TargetPct = pattern.TargetPct,
                                StopPct = pattern.StopPct,
                                MaxCandles = pattern.MaxCandles,
                                Status = ChartPatternRules.Open,
                                LastDate = entry.Date.Date,
                                LastClose = entry.Close,
                                CandlesElapsed = 0,
                                ResultPct = 0,
                                ResultAmount = PatternMatcher.ResultAmount(pattern.Amount, 0, pattern.Commission),
                                CreatedAt = DateTime.Now
                            };
                            _context.PatternSignals.Add(signal);
                            valueSignals.Add(signal);
                            result.NewSignals++;
                        }
                    }
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }

                Detach(_context.ChangeTracker.Entries<PatternSignal>().Select(e => (object)e.Entity).ToList());
                result.Success = true;
                return result;
            }, cancellationToken);

        // ---------------------------------------------------------------- Señales

        public Task<List<PatternSignal>> GetSignalsAsync() => _gate.RunAsync(async () =>
            await _context.PatternSignals.AsNoTracking()
                .OrderBy(s => s.Status == ChartPatternRules.Open ? 0 : 1)
                .ThenByDescending(s => s.SignalDate)
                .ThenBy(s => s.DisplayName)
                .ToListAsync());

        public Task<List<PatternSignal>> GetHomeSignalsAsync() => _gate.RunAsync(async () =>
        {
            var since = DateTime.Now.AddDays(-ChartPatternRules.HomeClosedDays);
            return await _context.PatternSignals.AsNoTracking()
                .Where(s => s.Status == ChartPatternRules.Open || (s.ClosedAt != null && s.ClosedAt >= since))
                .OrderBy(s => s.Status == ChartPatternRules.Open ? 0 : 1)
                .ThenByDescending(s => s.SignalDate)
                .ToListAsync();
        });

        public Task<PatternResult> UpdateSignalAsync(int signalId, decimal amount, decimal commission) => _gate.RunAsync(async () =>
        {
            var signal = await _context.PatternSignals.FirstOrDefaultAsync(s => s.Id == signalId);
            if (signal == null)
            {
                return PatternResult.Fail("La señal ya no existe.");
            }
            if (signal.Status != ChartPatternRules.Open)
            {
                return PatternResult.Fail("Una señal cerrada no se edita.");
            }
            if (amount <= 0)
            {
                return PatternResult.Fail("El importe debe ser mayor que 0.");
            }
            if (commission < 0)
            {
                return PatternResult.Fail("La comisión no puede ser negativa.");
            }

            signal.Amount = Math.Round(amount, 2);
            signal.Commission = Math.Round(commission, 2);
            signal.ResultAmount = PatternMatcher.ResultAmount(signal.Amount, signal.ResultPct, signal.Commission);
            await _context.SaveChangesAsync();
            Detach(new object[] { signal });
            return PatternResult.Ok(signalId);
        });

        public Task<PatternResult> DeleteSignalAsync(int signalId) => _gate.RunAsync(async () =>
        {
            var signal = await _context.PatternSignals.FirstOrDefaultAsync(s => s.Id == signalId);
            if (signal == null)
            {
                return PatternResult.Fail("La señal ya no existe.");
            }
            _context.PatternSignals.Remove(signal);
            await _context.SaveChangesAsync();
            return PatternResult.Ok();
        });

        public Task<string?> GetPatternNameForCaptureAsync(string captureFolder) => _gate.RunAsync(() => FindPatternNameAsync(captureFolder));

        public Task<bool> HasActivePatternsAsync() => _gate.RunAsync(() =>
            _context.ChartPatterns.AsNoTracking().AnyAsync(p => p.Threshold != null && !p.IsPaused));

        // ---------------------------------------------------------------- Ayudas (sin puerta: las llaman los métodos públicos)

        private async Task<string?> FindPatternNameAsync(string captureFolder)
        {
            var normalized = NormalizeFolder(captureFolder);
            var candidates = await _context.ChartPatterns.AsNoTracking()
                .Where(p => p.CaptureFolder != null)
                .Select(p => new { p.Name, p.CaptureFolder })
                .ToListAsync();
            return candidates.FirstOrDefault(c => string.Equals(NormalizeFolder(c.CaptureFolder!), normalized, StringComparison.OrdinalIgnoreCase))?.Name;
        }

        private static string NormalizeFolder(string folder)
        {
            try
            {
                return Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return folder;
            }
        }

        private async Task<string> UniqueNameAsync(string baseName)
        {
            var names = await _context.ChartPatterns.AsNoTracking().Select(p => p.Name).ToListAsync();
            var name = baseName;
            for (int k = 2; names.Any(n => string.Equals(n.Trim(), name, StringComparison.OrdinalIgnoreCase)); k++)
            {
                name = $"{baseName} ({k})";
            }
            return name;
        }

        private async Task<string?> NameErrorAsync(string? name, int? exceptId)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return "El nombre es obligatorio.";
            }
            if (trimmed.Length > 80)
            {
                return "El nombre no puede superar los 80 caracteres.";
            }
            var names = await _context.ChartPatterns.AsNoTracking()
                .Where(p => exceptId == null || p.Id != exceptId)
                .Select(p => p.Name)
                .ToListAsync();
            return names.Any(n => string.Equals(n.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                ? "Ya hay un patrón con ese nombre."
                : null;
        }

        private static string? ValidateSettings(ChartPattern s)
        {
            if (!ChartPatternRules.Directions.Contains(s.Direction))
            {
                return "Elige Compra o Venta.";
            }
            if (s.Amount <= 0)
            {
                return "El importe debe ser mayor que 0.";
            }
            if (s.Commission < 0)
            {
                return "La comisión no puede ser negativa.";
            }
            if (s.TargetPct <= 0)
            {
                return "El objetivo debe ser mayor que 0.";
            }
            if (s.StopPct <= 0 || s.StopPct > 100)
            {
                return "La pérdida máxima debe estar entre 0 y 100.";
            }
            if (s.MaxCandles < 1 || s.MaxCandles > 1000)
            {
                return "El plazo debe estar entre 1 y 1000 velas.";
            }
            if (s.VolumeFactor < 1 || s.VolatilityFactor < 1)
            {
                return "Los factores de volumen y volatilidad deben ser 1 o más.";
            }
            if (s.SegmentMarginPts < 0 || s.SegmentMarginPts > 100)
            {
                return "El margen de los tramos debe estar entre 0 y 100 puntos.";
            }
            return null;
        }

        /// <summary>Forma, tramos y filtros del patrón a partir de sus velas guardadas</summary>
        private async Task<PatternProfile> LoadProfileAsync(ChartPattern pattern)
        {
            var points = await _context.ChartPatternPoints.AsNoTracking()
                .Where(p => p.ChartPatternId == pattern.Id)
                .OrderBy(p => p.Position)
                .ToListAsync();

            var cutOffsets = new List<int>();
            for (int i = 1; i < points.Count; i++)
            {
                if (points[i].Segment != points[i - 1].Segment)
                {
                    cutOffsets.Add(i);
                }
            }

            var asHistory = points.Select(p => new PriceHistoryPoint
            {
                Date = p.Date,
                Open = p.Open,
                High = p.High,
                Low = p.Low,
                Close = p.Close,
                Volume = p.Volume,
                TradedValue = p.TradedValue
            }).ToList();
            var shares = asHistory.Count > 0
                ? PatternMatcher.SegmentUpShares(asHistory, 0, asHistory.Count - 1, cutOffsets)
                : new List<decimal?>();

            return new PatternProfile
            {
                Closes = points.Select(p => p.Close).ToList(),
                CutOffsets = cutOffsets,
                SegmentUpShares = shares,
                RelativeVolume = pattern.RelativeVolume,
                Volatility20 = pattern.Volatility20,
                VolumeFactor = pattern.VolumeFactor,
                VolatilityFactor = pattern.VolatilityFactor,
                SegmentMarginPts = pattern.SegmentMarginPts
            };
        }

        /// <summary>
        /// Empresas de /companies y símbolos de las listas que no son empresas (RF-6). Da de alta los símbolos nuevos y borra
        /// los que ya no están en ninguna lista, con su histórico.
        /// </summary>
        private async Task<List<WatchedValue>> GetWatchedValuesAsync()
        {
            var companies = await _context.CompanyDetails.AsNoTracking()
                .Where(c => c.Ticker != null && c.Ticker != "")
                .Select(c => new { c.Id, c.Name, c.Ticker, c.CurrencyCode })
                .ToListAsync();
            var companyTickers = new HashSet<string>(companies.Select(c => c.Ticker.Trim().ToUpperInvariant()));

            var items = await _context.WatchlistItems.AsNoTracking()
                .Select(i => new { i.Symbol, i.ResolvedSymbol, i.DisplayName, i.QuoteCurrency })
                .ToListAsync();
            var listSymbols = items
                .Select(i => new
                {
                    Symbol = (string.IsNullOrWhiteSpace(i.ResolvedSymbol) ? i.Symbol : i.ResolvedSymbol).Trim().ToUpperInvariant(),
                    Raw = i.Symbol.Trim().ToUpperInvariant(),
                    i.DisplayName,
                    i.QuoteCurrency
                })
                .Where(i => i.Symbol.Length > 0 && !companyTickers.Contains(i.Symbol) && !companyTickers.Contains(i.Raw))
                .GroupBy(i => i.Symbol)
                .Select(g => g.First())
                .ToList();

            var tracked = await _context.TrackedSymbols.ToListAsync();
            foreach (var item in listSymbols.Where(i => !tracked.Any(t => t.Symbol == i.Symbol)))
            {
                var added = new TrackedSymbol
                {
                    Symbol = item.Symbol,
                    Name = string.IsNullOrWhiteSpace(item.DisplayName) ? item.Symbol : item.DisplayName.Trim(),
                    Currency = CurrencyFormatter.Normalize(item.QuoteCurrency)
                };
                _context.TrackedSymbols.Add(added);
                tracked.Add(added);
            }

            // Un símbolo que ya no está en ninguna lista pierde su histórico (RF-6)
            var gone = tracked.Where(t => !listSymbols.Any(i => i.Symbol == t.Symbol)).ToList();
            foreach (var symbol in gone)
            {
                var symbolPoints = await _context.SymbolPricePoints.Where(p => p.TrackedSymbolId == symbol.Id).ToListAsync();
                _context.SymbolPricePoints.RemoveRange(symbolPoints);
                var key = PriceHistoryService.GetSymbolCompleteKey(symbol.Id);
                var setting = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
                if (setting != null)
                {
                    _context.AppSettings.Remove(setting);
                }
                _context.TrackedSymbols.Remove(symbol);
                tracked.Remove(symbol);
            }

            if (_context.ChangeTracker.HasChanges())
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            Detach(_context.ChangeTracker.Entries()
                .Where(e => e.Entity is TrackedSymbol or SymbolPricePoint or AppSetting)
                .Select(e => e.Entity)
                .ToList());

            var values = companies
                .OrderBy(c => c.Name)
                .Select(c => new WatchedValue
                {
                    Series = ChartSeriesRef.ForCompany(c.Id, c.Ticker, c.Name),
                    CompanyId = c.Id,
                    Symbol = c.Ticker,
                    Name = c.Name,
                    Currency = CurrencyFormatter.Normalize(c.CurrencyCode)
                })
                .ToList();
            values.AddRange(tracked.OrderBy(t => t.Name).Select(t => new WatchedValue
            {
                Series = ChartSeriesRef.ForSymbol(t.Id, t.Symbol, t.Name),
                TrackedSymbolId = t.Id,
                Symbol = t.Symbol,
                Name = t.Name,
                Currency = CurrencyFormatter.Normalize(t.Currency)
            }));
            return values;
        }

        /// <summary>
        /// Deja al día el histórico diario del valor: en las listas, la primera vez baja los años de D19; en las empresas solo
        /// refresca los días nuevos si <paramref name="refreshCompanies"/>. Devuelve un aviso si falla (se sigue con el resto).
        /// </summary>
        private async Task<string?> EnsureHistoryAsync(WatchedValue value, bool refreshCompanies, CancellationToken cancellationToken)
        {
            try
            {
                if (value.TrackedSymbolId != null)
                {
                    var ok = await _priceHistory.EnsureDailyCoverageAsync(value.Series,
                        DateTime.Today.AddYears(-ChartPatternRules.SymbolHistoryYears), cancellationToken);
                    return ok ? null : $"{value.Name}: no se pudo descargar su histórico.";
                }

                if (refreshCompanies)
                {
                    var refreshed = await _priceHistory.GetSeriesHistoryWithStatusAsync(value.Series, ChartGranularity.Daily, false);
                    return refreshed.RefreshFailed ? $"{value.Name}: no se pudieron descargar los días nuevos; se usa lo guardado." : null;
                }
                return null;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return $"{value.Name}: no se pudo actualizar su histórico.";
            }
        }

        private async Task<List<PriceHistoryPoint>> LoadClosedAsync(WatchedValue value, string granularity)
        {
            var history = await _priceHistory.GetCachedSeriesHistoryAsync(value.Series, ChartPatternRules.ToGranularity(granularity));
            return PatternMatcher.ClosedCandles(history.Points, granularity, DateTime.Today);
        }

        private static bool IsSource(ChartPattern pattern, WatchedValue value) =>
            (pattern.SourceCompanyId != null && pattern.SourceCompanyId == value.CompanyId)
            || string.Equals(pattern.SourceSymbol.Trim(), value.Symbol.Trim(), StringComparison.OrdinalIgnoreCase);

        private static bool SameValue(PatternSignal signal, WatchedValue value) =>
            signal.CompanyId != null
                ? signal.CompanyId == value.CompanyId
                : signal.TrackedSymbolId != null && signal.TrackedSymbolId == value.TrackedSymbolId;

        private static void ApplyStep(PatternSignal signal, SimulationStep step)
        {
            signal.LastDate = step.LastDate;
            signal.LastClose = step.LastClose;
            signal.CandlesElapsed = step.CandlesElapsed;
            signal.ResultPct = Math.Round(step.ResultPct, 4);
            signal.ResultAmount = PatternMatcher.ResultAmount(signal.Amount, signal.ResultPct, signal.Commission);
            if (step.CloseReason != null)
            {
                CloseSignal(signal, step.CloseReason);
            }
        }

        private static void CloseSignal(PatternSignal signal, string reason)
        {
            signal.Status = ChartPatternRules.Closed;
            signal.CloseReason = reason;
            signal.ClosedAt = DateTime.Now;
        }

        private void Detach(IEnumerable<object> entities)
        {
            foreach (var entity in entities)
            {
                _context.Entry(entity).State = EntityState.Detached;
            }
        }

        // ---------------------------------------------------------------- Lectura de la captura

        private sealed class CapturePoints
        {
            public List<ChartPatternPoint> Points { get; } = new();
            public decimal? LastVolatility { get; set; }
        }

        /// <summary>Lee metadata.json y data.csv de una captura y comprueba que sirve como patrón (RF-2)</summary>
        private static PatternCaptureCheck ReadCapture(string captureFolder, out CapturePoints capture)
        {
            capture = new CapturePoints();
            var check = new PatternCaptureCheck();
            try
            {
                var metadataPath = Path.Combine(captureFolder, PriceDatasetService.MetadataFile);
                var dataPath = Path.Combine(captureFolder, PriceDatasetService.DataFile);
                if (!File.Exists(metadataPath) || !File.Exists(dataPath))
                {
                    check.Error = "La captura ya no existe o le faltan ficheros.";
                    return check;
                }

                var metadata = JsonNode.Parse(File.ReadAllText(metadataPath)) as JsonObject;
                check.Ticker = metadata?["company"]?["ticker"]?.GetValue<string>() ?? string.Empty;
                check.CompanyName = metadata?["company"]?["name"]?.GetValue<string>() ?? string.Empty;
                check.Granularity = metadata?["granularity"]?.GetValue<string>() ?? string.Empty;
                if (!ChartPatternRules.IsSupportedGranularity(check.Granularity))
                {
                    check.Error = "Solo sirven como patrón las capturas en Diario o Semanal.";
                    return check;
                }

                var lines = File.ReadAllLines(dataPath).Where(l => l.Trim().Length > 0).ToList();
                if (lines.Count < 2)
                {
                    check.Error = "La captura no tiene datos.";
                    return check;
                }
                var header = lines[0].Split(',').Select(h => h.Trim()).ToList();
                int Col(string name) => header.IndexOf(name);
                int date = Col("date"), open = Col("open"), high = Col("high"), low = Col("low"), close = Col("close"),
                    volume = Col("volume"), traded = Col("traded_value"), segment = Col("segment"), volatility = Col("volatility_20");
                if (date < 0 || open < 0 || high < 0 || low < 0 || close < 0 || volume < 0)
                {
                    check.Error = "El data.csv de la captura no tiene las columnas esperadas.";
                    return check;
                }

                static decimal Dec(string s) => decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0m;
                foreach (var line in lines.Skip(1))
                {
                    var cells = line.Split(',');
                    if (cells.Length < header.Count
                        || !DateTime.TryParse(cells[date], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                    {
                        continue;
                    }
                    capture.Points.Add(new ChartPatternPoint
                    {
                        Date = day.Date,
                        Open = Dec(cells[open]),
                        High = Dec(cells[high]),
                        Low = Dec(cells[low]),
                        Close = Dec(cells[close]),
                        Volume = long.TryParse(cells[volume], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0,
                        TradedValue = traded >= 0 ? Dec(cells[traded]) : 0m,
                        Segment = segment >= 0 && int.TryParse(cells[segment], out var sg) && sg > 0 ? sg : 1
                    });
                    if (volatility >= 0)
                    {
                        capture.LastVolatility = cells[volatility].Length > 0 ? Dec(cells[volatility]) : null;
                    }
                }

                check.Candles = capture.Points.Count;
                check.From = capture.Points.FirstOrDefault()?.Date;
                check.To = capture.Points.LastOrDefault()?.Date;
                if (capture.Points.Count < ChartPatternRules.MinCandles)
                {
                    check.Error = $"Un patrón necesita al menos {ChartPatternRules.MinCandles} velas; esta captura tiene {capture.Points.Count}.";
                    return check;
                }
                if (capture.Points.Select(p => p.Close).Distinct().Count() < 2)
                {
                    check.Error = "La captura es plana (el precio no se mueve): no sirve como patrón.";
                    return check;
                }

                check.CanUse = true;
                return check;
            }
            catch (Exception)
            {
                check.Error = "No se pudo leer la captura.";
                return check;
            }
        }
    }
}
