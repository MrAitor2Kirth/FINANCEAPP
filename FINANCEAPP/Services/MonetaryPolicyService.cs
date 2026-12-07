using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using FINANCEAPP.Data;
using FINANCEAPP.Models;
using Microsoft.EntityFrameworkCore;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Política monetaria (SPEC-24-01). Las series salen de FRED (con la clave del almacén seguro), del portal de datos
    /// del BCE y de la API del Banco de Japón (sin clave). La descarga va fuera de la BD; cada acceso a la BD pasa por
    /// <see cref="DbAccessGate"/>, porque Inicio comparte el contexto con las listas de seguimiento.
    /// </summary>
    public class MonetaryPolicyService : IMonetaryPolicyService
    {
        private const string LastUpdateKey = "Macro.LastUpdate";
        private const string LoadedPrefix = "Macro.Loaded.";
        private const string SeriesPrefix = "Macro.Series.";
        private const string ErrorPrefix = "Macro.Error.";
        private const string StrongMoveKey = "Macro.StrongMoveThreshold";
        private const string SpreadThresholdKey = "Macro.SpreadThreshold";
        private const string StableBandKey = "Macro.StableBand";
        private const int MaxErrorLength = 200;
        private const int MaxSeriesIdLength = 80;

        private const string FredBaseUrl = "https://api.stlouisfed.org/fred/series/observations";
        private const string EcbBaseUrl = "https://data-api.ecb.europa.eu/service/data/";
        private const string BojBaseUrl = "https://www.stat-search.boj.or.jp/api/v1/getDataCode";

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly AppDbContext _context;
        private readonly HttpClient _httpClient;
        private readonly IFredApiKeyStore _keyStore;
        private readonly DbAccessGate _gate;

        public MonetaryPolicyService(AppDbContext context, HttpClient httpClient, IFredApiKeyStore keyStore, DbAccessGate gate)
        {
            _context = context;
            _httpClient = httpClient;
            _keyStore = keyStore;
            _gate = gate;

            if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
            {
                _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("FINANCEAPP/1.0");
            }
        }

        // ================================================================== Lectura

        public async Task<MacroOverview> GetOverviewAsync()
        {
            var hasKey = await _keyStore.HasKeyAsync();
            return await _gate.RunAsync(async () =>
            {
                var settingsRows = await LoadMacroSettingsAsync();
                var settings = ParseSettings(settingsRows);
                var overview = new MacroOverview
                {
                    HasKey = hasKey,
                    Settings = settings,
                    LastUpdate = ParseDate(settingsRows.GetValueOrDefault(LastUpdateKey)),
                    UnseenAlerts = await _context.MacroAlerts.AsNoTracking().CountAsync(a => a.SeenAt == null)
                };

                // Solo lo necesario para las variaciones: el último año (y un poco más) de cada indicador
                var lastDates = await _context.MacroSeriesPoints.AsNoTracking()
                    .GroupBy(p => p.IndicatorKey)
                    .Select(g => new { Key = g.Key, Last = g.Max(p => p.Date) })
                    .ToListAsync();
                var pointsByKey = new Dictionary<string, List<MacroValue>>();
                if (lastDates.Count > 0)
                {
                    var cut = lastDates.Min(l => l.Last).AddDays(-400);
                    var rows = await _context.MacroSeriesPoints.AsNoTracking()
                        .Where(p => p.Date >= cut)
                        .Select(p => new { p.IndicatorKey, p.Date, p.Value })
                        .ToListAsync();
                    pointsByKey = rows
                        .GroupBy(r => r.IndicatorKey)
                        .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Date).Select(r => new MacroValue(r.Date, r.Value)).ToList());
                }

                foreach (var zone in MacroIndicatorCatalog.Zones)
                {
                    var zoneOverview = new MacroZoneOverview { Zone = zone };
                    foreach (var indicator in MacroIndicatorCatalog.ForZone(zone.Key))
                    {
                        var points = indicator.Kind == MacroIndicatorKind.Spread
                            ? MacroRules.BuildSpread(pointsByKey.GetValueOrDefault(MacroIndicatorCatalog.SpainBondKey) ?? new(),
                                pointsByKey.GetValueOrDefault(MacroIndicatorCatalog.GermanyBondKey) ?? new())
                            : pointsByKey.GetValueOrDefault(indicator.Key) ?? new List<MacroValue>();
                        var summary = MacroRules.Summarize(indicator, points, settings);
                        summary.Error = indicator.Kind == MacroIndicatorKind.Spread
                            ? settingsRows.GetValueOrDefault(ErrorPrefix + MacroIndicatorCatalog.SpainBondKey)
                              ?? settingsRows.GetValueOrDefault(ErrorPrefix + MacroIndicatorCatalog.GermanyBondKey)
                            : settingsRows.GetValueOrDefault(ErrorPrefix + indicator.Key);
                        zoneOverview.Indicators.Add(summary);
                    }

                    overview.Zones.Add(zoneOverview);
                }

                return overview;
            });
        }

        public Task<List<MacroValue>> GetIndicatorSeriesAsync(string indicatorKey) =>
            _gate.RunAsync(() => LoadSeriesAsync(indicatorKey));

        public async Task<List<PriceHistoryPoint>> GetComparisonPointsAsync(string indicatorKey)
        {
            var indicator = MacroIndicatorCatalog.Find(indicatorKey);
            if (indicator == null)
            {
                return new List<PriceHistoryPoint>();
            }

            var series = await LoadSeriesAsync(indicator.Key);
            return series.Select(p =>
            {
                var value = MacroRules.DisplayValue(indicator, p.Value);
                return new PriceHistoryPoint { Date = p.Date, Open = value, High = value, Low = value, Close = value };
            }).ToList();
        }

        private async Task<List<MacroValue>> LoadSeriesAsync(string indicatorKey)
        {
            var indicator = MacroIndicatorCatalog.Find(indicatorKey);
            if (indicator == null)
            {
                return new List<MacroValue>();
            }

            if (indicator.Kind == MacroIndicatorKind.Spread)
            {
                return MacroRules.BuildSpread(await LoadPointsAsync(MacroIndicatorCatalog.SpainBondKey, null),
                    await LoadPointsAsync(MacroIndicatorCatalog.GermanyBondKey, null));
            }

            return await LoadPointsAsync(indicator.Key, null);
        }

        private async Task<List<MacroValue>> LoadPointsAsync(string key, DateTime? from)
        {
            var query = _context.MacroSeriesPoints.AsNoTracking().Where(p => p.IndicatorKey == key);
            if (from.HasValue)
            {
                query = query.Where(p => p.Date >= from.Value);
            }

            var rows = await query.OrderBy(p => p.Date).Select(p => new { p.Date, p.Value }).ToListAsync();
            return rows.Select(r => new MacroValue(r.Date, r.Value)).ToList();
        }

        // ================================================================== Avisos

        public Task<List<MacroAlert>> GetAlertsAsync(bool onlyUnseen, int? take = null) =>
            _gate.RunAsync(async () =>
            {
                var query = _context.MacroAlerts.AsNoTracking();
                if (onlyUnseen)
                {
                    query = query.Where(a => a.SeenAt == null);
                }

                query = query.OrderByDescending(a => a.ObservationDate).ThenByDescending(a => a.Id);
                if (take.HasValue)
                {
                    query = query.Take(take.Value);
                }

                return await query.ToListAsync();
            });

        public Task SetSeenAsync(int alertId, bool seen) =>
            _gate.RunAsync(async () =>
            {
                var alert = await _context.MacroAlerts.FirstOrDefaultAsync(a => a.Id == alertId);
                if (alert == null)
                {
                    return;
                }

                alert.SeenAt = seen ? alert.SeenAt ?? DateTime.Now : null;
                await _context.SaveChangesAsync();
            });

        // ================================================================== Ajustes

        public Task<MacroSettings> GetSettingsAsync() =>
            _gate.RunAsync(async () => ParseSettings(await LoadMacroSettingsAsync()));

        public async Task<AppSettingResult> SaveSettingsAsync(MacroSettings settings)
        {
            if (settings.StrongMovePercent < 0.1m || settings.StrongMovePercent > 50m)
            {
                return AppSettingResult.Fail("El umbral de movimiento fuerte debe estar entre 0,1 % y 50 %.");
            }

            if (settings.SpreadThreshold < 1m || settings.SpreadThreshold > 2000m)
            {
                return AppSettingResult.Fail("El umbral de la prima de riesgo debe estar entre 1 y 2.000 puntos básicos.");
            }

            if (settings.StableBandPercent < 0m || settings.StableBandPercent > 10m)
            {
                return AppSettingResult.Fail("La banda de «Estable» debe estar entre 0 % y 10 %.");
            }

            return await _gate.RunAsync(async () =>
            {
                try
                {
                    await SetSettingAsync(StrongMoveKey, settings.StrongMovePercent.ToString(Inv));
                    await SetSettingAsync(SpreadThresholdKey, settings.SpreadThreshold.ToString(Inv));
                    await SetSettingAsync(StableBandKey, settings.StableBandPercent.ToString(Inv));
                    await _context.SaveChangesAsync();
                    return AppSettingResult.Ok();
                }
                catch (Exception ex)
                {
                    DiscardPendingChanges();
                    Console.WriteLine($"Error al guardar los ajustes de política monetaria: {ex.Message}");
                    return AppSettingResult.Fail("No se pudieron guardar los ajustes de política monetaria.");
                }
            });
        }

        public Task<Dictionary<string, string>> GetSeriesIdsAsync() =>
            _gate.RunAsync(async () =>
            {
                var rows = await LoadMacroSettingsAsync();
                return MacroIndicatorCatalog.Indicators
                    .Where(i => i.IsDownloaded)
                    .ToDictionary(i => i.Key, i => ResolveSeriesId(i, rows));
            });

        public async Task<AppSettingResult> ChangeSeriesAsync(string indicatorKey, string? seriesId)
        {
            var indicator = MacroIndicatorCatalog.Find(indicatorKey);
            if (indicator == null || !indicator.IsDownloaded)
            {
                return AppSettingResult.Fail("Ese indicador no tiene una serie que se pueda cambiar.");
            }

            var value = (seriesId ?? string.Empty).Trim();
            if (value.Length > MaxSeriesIdLength)
            {
                return AppSettingResult.Fail($"La serie no puede superar los {MaxSeriesIdLength} caracteres.");
            }

            if (value.Any(char.IsWhiteSpace))
            {
                return AppSettingResult.Fail("La serie no puede llevar espacios.");
            }

            if (indicator.Source != MacroSource.Fred && value.Length > 0 && !value.Contains('/'))
            {
                return AppSettingResult.Fail(indicator.Source == MacroSource.Ecb
                    ? "La serie del BCE se escribe como «flujo/clave» (p. ej. BSI/M.U2.Y.V.M20.X.1.U2.2300.Z01.E)."
                    : "La serie del Banco de Japón se escribe como «base/código» (p. ej. MD02/MAM1XAM2M2MO).");
            }

            if (string.Equals(value, indicator.DefaultSeriesId, StringComparison.Ordinal))
            {
                value = string.Empty;
            }

            return await _gate.RunAsync(async () =>
            {
                var rows = await LoadMacroSettingsAsync();
                var current = ResolveSeriesId(indicator, rows);
                var next = value.Length == 0 ? indicator.DefaultSeriesId : value;
                if (string.Equals(current, next, StringComparison.Ordinal))
                {
                    return AppSettingResult.Ok();
                }

                await using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    await _context.MacroSeriesPoints.Where(p => p.IndicatorKey == indicator.Key).ExecuteDeleteAsync();
                    await RemoveSettingAsync(LoadedPrefix + indicator.Key);
                    await RemoveSettingAsync(ErrorPrefix + indicator.Key);
                    if (value.Length == 0)
                    {
                        await RemoveSettingAsync(SeriesPrefix + indicator.Key);
                    }
                    else
                    {
                        await SetSettingAsync(SeriesPrefix + indicator.Key, value);
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return AppSettingResult.Ok();
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    DiscardPendingChanges();
                    Console.WriteLine($"Error al cambiar la serie de {indicator.Key}: {ex.Message}");
                    return AppSettingResult.Fail("No se pudo cambiar la serie; no se ha borrado nada.");
                }
            });
        }

        public async Task<AppSettingResult> TestKeyAsync(string key)
        {
            var value = (key ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return AppSettingResult.Fail("Escribe la clave de API de FRED.");
            }

            var (points, error) = await DownloadFredAsync("WALCL", value, DateTime.Today.AddDays(-60));
            if (error != null)
            {
                return AppSettingResult.Fail(error);
            }

            return points!.Count > 0
                ? AppSettingResult.Ok()
                : AppSettingResult.Fail("La clave responde, pero FRED no ha devuelto datos de prueba.");
        }

        // ================================================================== Actualización (RF-4 y RF-8)

        public async Task<bool> IsRefreshDueAsync()
        {
            if (!await _keyStore.HasKeyAsync())
            {
                return false;
            }

            return await _gate.RunAsync(async () =>
            {
                var rows = await LoadMacroSettingsAsync();
                var last = ParseDate(rows.GetValueOrDefault(LastUpdateKey));
                return !last.HasValue || DateTime.Now - last.Value >= MacroRules.AutoRefreshInterval;
            });
        }

        public async Task<MacroRefreshSummary> RefreshAsync(bool force, IProgress<MacroRefreshProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await RefreshCoreAsync(force, progress, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Cancelada mientras esperaba la puerta: lo que no se guardó se descarta (se repite en la siguiente)
                return new MacroRefreshSummary { Cancelled = true };
            }
        }

        /// <summary>
        /// Cada paso con la BD espera la puerta con el token: si se cancela mientras espera (p. ej. al salir de Inicio con
        /// el gráfico abierto), no se queda bloqueado. Una vez dentro, el guardado termina.
        /// </summary>
        private async Task<MacroRefreshSummary> RefreshCoreAsync(bool force, IProgress<MacroRefreshProgress>? progress,
            CancellationToken cancellationToken)
        {
            var summary = new MacroRefreshSummary();
            var key = await _keyStore.GetKeyAsync();
            if (key == null)
            {
                summary.MissingKey = true;
                return summary;
            }

            if (!force && !await IsRefreshDueAsync())
            {
                summary.Skipped = true;
                return summary;
            }

            // Estado de partida de cada serie (con la puerta)
            var plan = await _gate.RunAsync(async () =>
            {
                var rows = await LoadMacroSettingsAsync();
                var lastDates = await _context.MacroSeriesPoints.AsNoTracking()
                    .GroupBy(p => p.IndicatorKey)
                    .Select(g => new { Key = g.Key, Last = g.Max(p => p.Date) })
                    .ToDictionaryAsync(g => g.Key, g => g.Last);
                return MacroIndicatorCatalog.Indicators
                    .Where(i => i.IsDownloaded)
                    .Select(i => new
                    {
                        Indicator = i,
                        SeriesId = ResolveSeriesId(i, rows),
                        Loaded = rows.ContainsKey(LoadedPrefix + i.Key) && lastDates.ContainsKey(i.Key),
                        Last = lastDates.TryGetValue(i.Key, out var last) ? last : (DateTime?)null
                    })
                    .ToList();
            }, cancellationToken);

            // Desde qué fecha se evalúan los avisos de cada indicador
            var alertFrom = new Dictionary<string, DateTime>();
            var settings = await _gate.RunAsync(async () => ParseSettings(await LoadMacroSettingsAsync()), cancellationToken);

            for (var index = 0; index < plan.Count; index++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    summary.Cancelled = true;
                    break;
                }

                var item = plan[index];
                progress?.Report(new MacroRefreshProgress { Done = index, Total = plan.Count, Name = item.Indicator.Name });

                DateTime? start = item.Loaded && item.Last.HasValue
                    ? MacroRules.RevisionStart(item.Indicator.Frequency, item.Last.Value)
                    : null;

                // Descarga fuera de la BD
                var (points, error) = await DownloadAsync(item.Indicator, item.SeriesId, key, start);
                summary.Attempted++;

                // El guardado siempre termina, aunque se haya cancelado mientras se esperaba a la fuente
                var saved = await _gate.RunAsync(() => SaveSeriesAsync(item.Indicator, points, error, start), cancellationToken);
                if (error != null || !saved)
                {
                    summary.Errors.Add($"{item.Indicator.Name}: {error ?? "no se pudo guardar"}");
                    continue;
                }

                summary.Updated++;
                alertFrom[item.Indicator.Key] = start ?? DateTime.Today.AddDays(-MacroRules.FirstDownloadAlertDays);
            }

            if (summary.Cancelled)
            {
                return summary;
            }

            progress?.Report(new MacroRefreshProgress { Done = plan.Count, Total = plan.Count, Name = "Avisos" });

            // La prima se evalúa si se actualizó alguno de los dos bonos
            var bondFroms = new[] { MacroIndicatorCatalog.SpainBondKey, MacroIndicatorCatalog.GermanyBondKey }
                .Where(alertFrom.ContainsKey)
                .Select(k => alertFrom[k])
                .ToList();
            if (bondFroms.Count > 0)
            {
                alertFrom[MacroIndicatorCatalog.SpreadKey] = bondFroms.Min();
            }

            summary.NewAlerts = await _gate.RunAsync(() => CreateAlertsAsync(alertFrom, settings), cancellationToken);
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
                    Console.WriteLine($"Error al guardar la fecha de actualización de política monetaria: {ex.Message}");
                }
            }, cancellationToken);

            return summary;
        }

        /// <summary>
        /// Sustituye el tramo descargado (o todo, en la primera descarga) en una transacción y apunta el error o la marca de
        /// primera descarga. Con error, solo apunta el error y conserva lo guardado.
        /// </summary>
        private async Task<bool> SaveSeriesAsync(MacroIndicator indicator, List<MacroValue>? points, string? error, DateTime? start)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                if (error != null || points == null)
                {
                    await SetSettingAsync(ErrorPrefix + indicator.Key, Truncate(error ?? "Sin datos.", MaxErrorLength));
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return false;
                }

                var toSave = points
                    .Where(p => !start.HasValue || p.Date >= start.Value)
                    .GroupBy(p => p.Date.Date)
                    .Select(g => g.Last())
                    .OrderBy(p => p.Date)
                    .ToList();

                var delete = _context.MacroSeriesPoints.Where(p => p.IndicatorKey == indicator.Key);
                if (start.HasValue)
                {
                    delete = delete.Where(p => p.Date >= start.Value);
                }

                await delete.ExecuteDeleteAsync();
                _context.MacroSeriesPoints.AddRange(toSave.Select(p => new MacroSeriesPoint
                {
                    IndicatorKey = indicator.Key,
                    Date = p.Date.Date,
                    Value = p.Value
                }));

                await SetSettingAsync(LoadedPrefix + indicator.Key, "true");
                await RemoveSettingAsync(ErrorPrefix + indicator.Key);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                // Miles de puntos no se quedan en el contexto compartido (cada SaveChanges los revisaría)
                foreach (var entry in _context.ChangeTracker.Entries<MacroSeriesPoint>().ToList())
                {
                    entry.State = EntityState.Detached;
                }

                return true;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                DiscardPendingChanges();
                Console.WriteLine($"Error al guardar la serie {indicator.Key}: {ex.Message}");
                return false;
            }
        }

        /// <summary>Evalúa las reglas en los indicadores actualizados e inserta los avisos que no existían</summary>
        private async Task<int> CreateAlertsAsync(Dictionary<string, DateTime> alertFrom, MacroSettings settings)
        {
            var created = 0;
            try
            {
                foreach (var (indicatorKey, from) in alertFrom)
                {
                    var indicator = MacroIndicatorCatalog.Find(indicatorKey);
                    if (indicator == null || indicator.Kind == MacroIndicatorKind.Bond)
                    {
                        continue;
                    }

                    // Un año y algo antes del tramo, para las variaciones de referencia
                    var since = from.AddDays(-400);
                    var points = indicator.Kind == MacroIndicatorKind.Spread
                        ? MacroRules.BuildSpread(await LoadPointsAsync(MacroIndicatorCatalog.SpainBondKey, since),
                            await LoadPointsAsync(MacroIndicatorCatalog.GermanyBondKey, since))
                        : await LoadPointsAsync(indicator.Key, since);

                    var drafts = MacroRules.Evaluate(indicator, points, from, settings);
                    if (drafts.Count == 0)
                    {
                        continue;
                    }

                    var existing = (await _context.MacroAlerts.AsNoTracking()
                            .Where(a => a.IndicatorKey == indicator.Key && a.ObservationDate >= from.Date)
                            .Select(a => new { a.Rule, a.ObservationDate })
                            .ToListAsync())
                        .Select(a => (a.Rule, a.ObservationDate.Date))
                        .ToHashSet();

                    foreach (var draft in drafts)
                    {
                        if (!existing.Add((draft.Rule, draft.ObservationDate.Date)))
                        {
                            continue;
                        }

                        _context.MacroAlerts.Add(new MacroAlert
                        {
                            Zone = draft.Zone,
                            IndicatorKey = draft.IndicatorKey,
                            Rule = draft.Rule,
                            ObservationDate = draft.ObservationDate.Date,
                            Message = draft.Message,
                            CreatedAt = DateTime.Now
                        });
                        created++;
                    }
                }

                await _context.SaveChangesAsync();
                return created;
            }
            catch (Exception ex)
            {
                DiscardPendingChanges();
                Console.WriteLine($"Error al crear los avisos de política monetaria: {ex.Message}");
                return 0;
            }
        }

        // ================================================================== Descarga

        private Task<(List<MacroValue>? Points, string? Error)> DownloadAsync(MacroIndicator indicator, string seriesId, string key, DateTime? start) =>
            indicator.Source switch
            {
                MacroSource.Ecb => DownloadEcbAsync(seriesId, start),
                MacroSource.Boj => DownloadBojAsync(seriesId, start),
                _ => DownloadFredAsync(seriesId, key, start)
            };

        /// <summary>Observaciones de FRED. La URL lleva la clave: nunca se registra ni va en un mensaje</summary>
        private async Task<(List<MacroValue>? Points, string? Error)> DownloadFredAsync(string seriesId, string key, DateTime? start)
        {
            var url = $"{FredBaseUrl}?series_id={Uri.EscapeDataString(seriesId)}&api_key={Uri.EscapeDataString(key)}&file_type=json";
            if (start.HasValue)
            {
                url += "&observation_start=" + start.Value.ToString("yyyy-MM-dd", Inv);
            }

            var (body, status, error) = await GetAsync(url, "FRED");
            if (error != null)
            {
                return (null, error);
            }

            try
            {
                using var document = JsonDocument.Parse(body!);
                var root = document.RootElement;
                if (status != HttpStatusCode.OK || root.TryGetProperty("error_message", out _))
                {
                    var message = root.TryGetProperty("error_message", out var m) ? m.GetString() ?? string.Empty : string.Empty;
                    return (null, DescribeFredError(status, message, seriesId));
                }

                var points = new List<MacroValue>();
                if (root.TryGetProperty("observations", out var observations))
                {
                    foreach (var observation in observations.EnumerateArray())
                    {
                        var date = observation.GetProperty("date").GetString();
                        var value = observation.GetProperty("value").GetString();
                        // «.» = dato ausente: se ignora esa fecha
                        if (DateTime.TryParseExact(date, "yyyy-MM-dd", Inv, DateTimeStyles.None, out var parsedDate)
                            && decimal.TryParse(value, NumberStyles.Float, Inv, out var parsedValue))
                        {
                            points.Add(new MacroValue(parsedDate, parsedValue));
                        }
                    }
                }

                return (points, null);
            }
            catch (JsonException)
            {
                return (null, status == HttpStatusCode.OK
                    ? "FRED ha devuelto una respuesta que no se entiende."
                    : DescribeFredError(status, string.Empty, seriesId));
            }
        }

        private static string DescribeFredError(HttpStatusCode status, string message, string seriesId)
        {
            if (message.Contains("api_key", StringComparison.OrdinalIgnoreCase)
                || status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return "La clave de FRED no es válida. Revísala en Configuración.";
            }

            if (message.Contains("does not exist", StringComparison.OrdinalIgnoreCase) || status == HttpStatusCode.NotFound)
            {
                return $"La serie {seriesId} no existe en FRED.";
            }

            if (status == HttpStatusCode.TooManyRequests)
            {
                return "FRED ha rechazado la consulta por exceso de peticiones; prueba más tarde.";
            }

            return $"FRED respondió con un error ({(int)status}).";
        }

        /// <summary>Serie del portal de datos del BCE («flujo/clave») en CSV, sin clave</summary>
        private async Task<(List<MacroValue>? Points, string? Error)> DownloadEcbAsync(string seriesId, DateTime? start)
        {
            var url = $"{EcbBaseUrl}{seriesId}?format=csvdata&detail=dataonly";
            if (start.HasValue)
            {
                url += "&startPeriod=" + start.Value.ToString("yyyy-MM", Inv);
            }

            var (body, status, error) = await GetAsync(url, "el BCE");
            if (error != null)
            {
                return (null, error);
            }

            // Sin datos en el tramo pedido, el BCE responde 404: no es un error
            if (status == HttpStatusCode.NotFound)
            {
                return start.HasValue ? (new List<MacroValue>(), null) : (null, $"La serie {seriesId} no existe en el BCE.");
            }

            if (status != HttpStatusCode.OK)
            {
                return (null, $"El BCE respondió con un error ({(int)status}).");
            }

            var lines = body!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0)
            {
                return (new List<MacroValue>(), null);
            }

            var header = SplitCsv(lines[0].TrimEnd('\r'));
            var timeColumn = header.IndexOf("TIME_PERIOD");
            var valueColumn = header.IndexOf("OBS_VALUE");
            if (timeColumn < 0 || valueColumn < 0)
            {
                return (null, "El BCE ha devuelto una respuesta que no se entiende.");
            }

            var points = new List<MacroValue>();
            foreach (var line in lines.Skip(1))
            {
                var fields = SplitCsv(line.TrimEnd('\r'));
                if (fields.Count <= Math.Max(timeColumn, valueColumn))
                {
                    continue;
                }

                if (TryParsePeriod(fields[timeColumn], out var date)
                    && decimal.TryParse(fields[valueColumn], NumberStyles.Float, Inv, out var value))
                {
                    points.Add(new MacroValue(date, value));
                }
            }

            return (points, null);
        }

        /// <summary>Serie de la API del Banco de Japón («base/código») en JSON, sin clave; sigue la paginación</summary>
        private async Task<(List<MacroValue>? Points, string? Error)> DownloadBojAsync(string seriesId, DateTime? start)
        {
            var parts = seriesId.Split('/', 2);
            if (parts.Length != 2)
            {
                return (null, "La serie del Banco de Japón debe escribirse como «base/código».");
            }

            var points = new List<MacroValue>();
            string? position = null;
            for (var page = 0; page < 20; page++)
            {
                var url = $"{BojBaseUrl}?format=json&lang=en&db={Uri.EscapeDataString(parts[0])}&code={Uri.EscapeDataString(parts[1])}"
                    + "&startDate=" + (start ?? new DateTime(1970, 1, 1)).ToString("yyyyMM", Inv);
                if (position != null)
                {
                    url += "&startPosition=" + Uri.EscapeDataString(position);
                }

                var (body, _, error) = await GetAsync(url, "el Banco de Japón");
                if (error != null)
                {
                    return (null, error);
                }

                try
                {
                    using var document = JsonDocument.Parse(body!);
                    var root = document.RootElement;
                    var apiStatus = root.TryGetProperty("STATUS", out var s) && s.TryGetInt32(out var code) ? code : 0;
                    if (apiStatus != 200)
                    {
                        var message = root.TryGetProperty("MESSAGE", out var m) ? m.GetString() ?? string.Empty : string.Empty;
                        return message.Contains("Nonexistent", StringComparison.OrdinalIgnoreCase)
                            ? (null, $"La serie {seriesId} no existe en el Banco de Japón.")
                            : (null, $"El Banco de Japón respondió con un error ({apiStatus}).");
                    }

                    foreach (var series in root.GetProperty("RESULTSET").EnumerateArray())
                    {
                        var values = series.GetProperty("VALUES");
                        var dates = values.GetProperty("SURVEY_DATES").EnumerateArray().ToList();
                        var numbers = values.GetProperty("VALUES").EnumerateArray().ToList();
                        for (var i = 0; i < Math.Min(dates.Count, numbers.Count); i++)
                        {
                            if (numbers[i].ValueKind == JsonValueKind.Number
                                && TryParsePeriod(dates[i].ToString(), out var date))
                            {
                                points.Add(new MacroValue(date, numbers[i].GetDecimal()));
                            }
                        }
                    }

                    position = root.TryGetProperty("NEXTPOSITION", out var next) && next.ValueKind != JsonValueKind.Null
                        ? next.ToString()
                        : null;
                    if (string.IsNullOrEmpty(position))
                    {
                        break;
                    }
                }
                catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
                {
                    return (null, "El Banco de Japón ha devuelto una respuesta que no se entiende.");
                }
            }

            return (points, null);
        }

        /// <summary>
        /// Petición GET con el timeout del cliente (10 s). Los errores no llevan la URL (puede contener la clave).
        /// Descomprime a mano las respuestas gzip (el Banco de Japón las envía así).
        /// </summary>
        private async Task<(string? Body, HttpStatusCode Status, string? Error)> GetAsync(string url, string sourceName)
        {
            try
            {
                using var response = await _httpClient.GetAsync(url);
                var bytes = await response.Content.ReadAsByteArrayAsync();
                if (bytes.Length > 2 && bytes[0] == 0x1f && bytes[1] == 0x8b)
                {
                    using var input = new MemoryStream(bytes);
                    using var gzip = new GZipStream(input, CompressionMode.Decompress);
                    using var output = new MemoryStream();
                    await gzip.CopyToAsync(output);
                    bytes = output.ToArray();
                }

                return (System.Text.Encoding.UTF8.GetString(bytes), response.StatusCode, null);
            }
            catch (TaskCanceledException)
            {
                return (null, 0, $"{Capitalize(sourceName)} no respondió en 10 segundos.");
            }
            catch (HttpRequestException)
            {
                return (null, 0, $"No se pudo conectar con {sourceName} (¿sin conexión?).");
            }
            catch (Exception)
            {
                return (null, 0, $"Error al consultar {sourceName}.");
            }
        }

        private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

        /// <summary>«2026-10», «2026-10-01», «202610» o «2026» → primer día del periodo</summary>
        private static bool TryParsePeriod(string text, out DateTime date)
        {
            text = text.Trim().Trim('"');
            if (DateTime.TryParseExact(text, new[] { "yyyy-MM-dd", "yyyy-MM", "yyyyMM", "yyyyMMdd", "yyyy" }, Inv, DateTimeStyles.None, out date))
            {
                return true;
            }

            date = default;
            return false;
        }

        /// <summary>Separa una línea CSV respetando las comillas</summary>
        private static List<string> SplitCsv(string line)
        {
            var fields = new List<string>();
            var current = new System.Text.StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = !quoted;
                    }
                }
                else if (c == ',' && !quoted)
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }

            fields.Add(current.ToString());
            return fields;
        }

        // ================================================================== AppSettings

        private async Task<Dictionary<string, string>> LoadMacroSettingsAsync()
        {
            var rows = await _context.AppSettings.AsNoTracking()
                .Where(s => s.Key.StartsWith("Macro."))
                .Select(s => new { s.Key, s.TextValue })
                .ToListAsync();
            return rows.Where(r => r.TextValue != null).ToDictionary(r => r.Key, r => r.TextValue!);
        }

        private static MacroSettings ParseSettings(IReadOnlyDictionary<string, string> rows)
        {
            static decimal Read(IReadOnlyDictionary<string, string> rows, string key, decimal fallback) =>
                rows.TryGetValue(key, out var text) && decimal.TryParse(text, NumberStyles.Float, Inv, out var value) ? value : fallback;

            return new MacroSettings
            {
                StrongMovePercent = Read(rows, StrongMoveKey, MacroRules.DefaultStrongMovePercent),
                SpreadThreshold = Read(rows, SpreadThresholdKey, MacroRules.DefaultSpreadThreshold),
                StableBandPercent = Read(rows, StableBandKey, MacroRules.DefaultStableBandPercent)
            };
        }

        private static string ResolveSeriesId(MacroIndicator indicator, IReadOnlyDictionary<string, string> rows) =>
            rows.TryGetValue(SeriesPrefix + indicator.Key, out var custom) && !string.IsNullOrWhiteSpace(custom)
                ? custom
                : indicator.DefaultSeriesId;

        private static DateTime? ParseDate(string? text) =>
            DateTime.TryParse(text, Inv, DateTimeStyles.RoundtripKind, out var date) ? date : null;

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

        private async Task RemoveSettingAsync(string key)
        {
            var row = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
            if (row != null)
            {
                _context.AppSettings.Remove(row);
            }
        }

        /// <summary>Tras un error, suelta solo los cambios pendientes de este módulo (el contexto es compartido)</summary>
        private void DiscardPendingChanges()
        {
            foreach (var entry in _context.ChangeTracker.Entries().ToList())
            {
                var isMacro = entry.Entity is MacroSeriesPoint or MacroAlert
                    || (entry.Entity is AppSetting setting && setting.Key.StartsWith("Macro."));
                if (!isMacro)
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

        private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];
    }
}
