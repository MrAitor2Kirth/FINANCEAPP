using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using FINANCEAPP.Data;
using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IPriceDatasetService"/> (SPEC-25-01). Lee el histórico guardado con
    /// <see cref="IPriceHistoryService"/> (sin descargar nada), calcula la volatilidad con
    /// <see cref="PriceStatsCalculator"/> y escribe la carpeta de la captura.
    /// </summary>
    public class PriceDatasetService : IPriceDatasetService
    {
        public const string DataFile = "data.csv";
        public const string MetadataFile = "metadata.json";
        public const string ReadmeFile = "README.md";
        public const string ImageFile = "chart.png";
        // 2: columnas candle y segment y tramos de volumen (RF-10, 24/12/2026)
        private const int SchemaVersion = 2;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly UTF8Encoding Utf8NoBom = new(false);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        // Columnas de data.csv: nombre, unidad y fórmula (se escriben también en metadata.json y README.md)
        private static readonly (string Name, string Unit, string Description)[] Columns =
        {
            ("date", "fecha ISO", "Fecha del periodo (inicio del periodo en semanal, mensual y anual; con hora en Horas)"),
            ("open", "divisa de la empresa", "Precio de apertura"),
            ("high", "divisa de la empresa", "Precio máximo"),
            ("low", "divisa de la empresa", "Precio mínimo"),
            ("close", "divisa de la empresa", "Precio de cierre"),
            ("volume", "acciones", "Acciones negociadas"),
            ("traded_value", "divisa de la empresa", "Dinero negociado aproximado, como las barras del gráfico: volume × close de cada sesión, sumado por periodo en semanal, mensual y anual"),
            ("change_pct", "%", "close / cierre anterior − 1"),
            ("gap_pct", "%", "open / cierre anterior − 1"),
            ("range_pct", "%", "(high − low) / close"),
            ("true_range", "divisa de la empresa", "el mayor de high − low, |high − cierre anterior| y |low − cierre anterior|"),
            ("atr_14", "divisa de la empresa", "media simple del rango verdadero de los 14 periodos anteriores"),
            ("volatility_20", "%", "desviación típica muestral de change_pct de los 20 periodos anteriores"),
            ("volatility_20_annualized", "%", "volatility_20 × √n (n = 252 diario, 52 semanal, 12 mensual, 1 anual; vacío en Horas)"),
            ("relative_volume_20", "veces", "volume / media del volumen de los 20 periodos anteriores"),
            ("z_score_20", "desviaciones", "(change_pct − media) / volatility_20, con los 20 periodos anteriores"),
            ("candle", "up / down / flat", "Color de la vela: up si close > open, down si close < open, flat si son iguales (como las barras de volumen del gráfico)"),
            ("segment", "número", "Tramo del recorte al que pertenece el periodo (desde 1; uno solo si no hay cortes)")
        };

        private readonly AppDbContext _context;
        private readonly IPriceHistoryService _priceHistory;
        private readonly IAppSettingsService _appSettings;

        public PriceDatasetService(AppDbContext context, IPriceHistoryService priceHistory, IAppSettingsService appSettings)
        {
            _context = context;
            _priceHistory = priceHistory;
            _appSettings = appSettings;
        }

        public async Task<List<DatasetCompanyOption>> GetCompaniesWithHistoryAsync()
        {
            return await _context.CompanyDetails
                .AsNoTracking()
                .Where(c => _context.PriceHistoryPoints.Any(p => p.CompanyId == c.Id))
                .OrderBy(c => c.Name)
                .Select(c => new DatasetCompanyOption { Id = c.Id, Name = c.Name, Ticker = c.Ticker })
                .ToListAsync();
        }

        public async Task<string> GetRootFolderAsync() => (await _appSettings.GetAnalysisSettingsAsync()).EffectiveFolder;

        // ---------------------------------------------------------------- Exportar

        public async Task<PriceDatasetResult> ExportAsync(PriceDatasetRequest request)
        {
            var isHourly = request.Granularity == ChartGranularity.Hourly;
            var from = isHourly ? request.From : request.From.Date;
            var to = isHourly ? request.To : request.To.Date;

            if (from > to)
            {
                return PriceDatasetResult.Fail("La fecha «desde» no puede ser posterior a «hasta».");
            }
            if (from.Date > DateTime.Today || to.Date > DateTime.Today)
            {
                return PriceDatasetResult.Fail("Las fechas no pueden ser futuras.");
            }
            if (isHourly && (request.InMemoryPoints == null || request.InMemoryPoints.Count == 0))
            {
                return PriceDatasetResult.Fail("Las barras de Horas solo se pueden exportar recortándolas en el gráfico abierto.");
            }

            var company = await _context.CompanyDetails.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CompanyId);
            if (company == null)
            {
                return PriceDatasetResult.Fail("La empresa no existe.");
            }

            var warnings = new List<string>();

            // Periodos en orden cronológico: Horas desde memoria; el resto, del histórico guardado con la agregación del gráfico
            List<PriceHistoryPoint> points;
            if (isHourly)
            {
                points = request.InMemoryPoints!.OrderBy(p => p.Date).ToList();
                warnings.Add("Las barras de Horas salen de la memoria del gráfico (no se guardan en la base): esta captura no se puede repetir por fechas.");
            }
            else
            {
                points = (await _priceHistory.GetCachedHistoryAsync(company.Id, request.Granularity)).Points
                    .OrderBy(p => p.Date)
                    .ToList();
            }

            var first = points.FindIndex(p => p.Date >= from);
            var last = points.FindLastIndex(p => p.Date <= to);
            if (points.Count == 0 || first < 0 || last < 0 || first > last)
            {
                return PriceDatasetResult.Fail("No hay cotizaciones guardadas de esa empresa en ese tramo.");
            }

            if (!isHourly)
            {
                var backfill = await _priceHistory.GetBackfillStateAsync(company.Id);
                if (first == 0 && points[0].Date > from)
                {
                    warnings.Add($"El histórico guardado empieza el {points[0].Date:dd/MM/yyyy}: la captura empieza ahí.");
                }
                if (!backfill.IsComplete)
                {
                    warnings.Add("El histórico de esta empresa aún no está completo: se exporta lo guardado en este momento.");
                }
            }
            if (first < PriceStatsCalculator.StatsWindow + 1)
            {
                warnings.Add("Hay menos de 21 periodos anteriores al tramo: algunas medidas de las primeras filas quedan vacías.");
            }
            if (!string.IsNullOrWhiteSpace(request.ImageWarning))
            {
                warnings.Add(request.ImageWarning!);
            }

            var rows = PriceStatsCalculator.Compute(points, first, last, request.Granularity);

            // Volumen por tramos (RF-10): los cortes llegan como fechas; por fechas, un solo tramo
            var cutIndexes = new List<int>();
            foreach (var cutDate in request.Cuts)
            {
                var index = points.FindIndex(first, last - first + 1, p => p.Date >= cutDate);
                if (index < 0)
                {
                    return PriceDatasetResult.Fail("Un corte de tramo queda fuera del recorte.");
                }
                cutIndexes.Add(index);
            }
            var cutError = PriceStatsCalculator.ValidateCuts(first, last, cutIndexes);
            if (cutError != null)
            {
                return PriceDatasetResult.Fail(cutError);
            }
            var segments = PriceStatsCalculator.ComputeVolumeSegments(points, first, last, cutIndexes);
            var candleSegments = new int[rows.Count];
            var candleKinds = new string[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                candleSegments[i] = 1 + cutIndexes.Count(c => c <= first + i);
                candleKinds[i] = PriceStatsCalculator.CandleKind(rows[i].Open, rows[i].Close);
            }

            var root = await GetRootFolderAsync();
            var tickerFolder = Path.Combine(root, SafeName(company.Ticker));
            var now = DateTime.Now;
            var baseName = $"{now:yyyyMMdd-HHmmss}_{GranularityToken(request.Granularity)}_{rows[0].Date:yyyy-MM-dd}_{rows[^1].Date:yyyy-MM-dd}";

            string tempFolder = string.Empty;
            try
            {
                Directory.CreateDirectory(tickerFolder);
                var finalFolder = UniqueFolder(tickerFolder, baseName);
                tempFolder = finalFolder + ".tmp";
                if (Directory.Exists(tempFolder))
                {
                    Directory.Delete(tempFolder, true);
                }
                Directory.CreateDirectory(tempFolder);

                var hasImage = request.ChartPng is { Length: > 0 };
                await File.WriteAllTextAsync(Path.Combine(tempFolder, DataFile), BuildCsv(rows, candleKinds, candleSegments), Utf8NoBom);
                await File.WriteAllTextAsync(Path.Combine(tempFolder, MetadataFile),
                    BuildMetadata(company, request, rows, segments, warnings, hasImage, now).ToJsonString(JsonOptions), Utf8NoBom);
                await File.WriteAllTextAsync(Path.Combine(tempFolder, ReadmeFile),
                    BuildReadme(company, request, rows, segments, warnings, hasImage), Utf8NoBom);
                if (hasImage)
                {
                    await File.WriteAllBytesAsync(Path.Combine(tempFolder, ImageFile), request.ChartPng!);
                }

                Directory.Move(tempFolder, finalFolder);

                return new PriceDatasetResult
                {
                    Success = true,
                    Folder = finalFolder,
                    Rows = rows.Count,
                    FirstDate = rows[0].Date,
                    LastDate = rows[^1].Date,
                    Warnings = warnings
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al guardar la captura de datos: {ex.Message}");
                try
                {
                    if (tempFolder.Length > 0 && Directory.Exists(tempFolder))
                    {
                        Directory.Delete(tempFolder, true);
                    }
                }
                catch
                {
                    // Si ni siquiera se puede limpiar, queda una carpeta .tmp que el listado ignora
                }
                return PriceDatasetResult.Fail($"No se pudo guardar la captura en la carpeta de análisis: {ex.Message}");
            }
        }

        // ---------------------------------------------------------------- Listar y borrar

        public async Task<PriceDatasetListResult> ListAsync(string? ticker = null)
        {
            var result = new PriceDatasetListResult { RootFolder = await GetRootFolderAsync() };
            try
            {
                if (!Directory.Exists(result.RootFolder))
                {
                    return result;
                }

                foreach (var companyDir in Directory.EnumerateDirectories(result.RootFolder))
                {
                    foreach (var captureDir in Directory.EnumerateDirectories(companyDir))
                    {
                        var info = ReadInfo(captureDir);
                        if (info == null)
                        {
                            continue;
                        }
                        if (!string.IsNullOrWhiteSpace(ticker) && !string.Equals(info.Ticker, ticker.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        result.Items.Add(info);
                    }
                }

                result.Items = result.Items
                    .OrderByDescending(i => i.CreatedAt ?? DateTime.MinValue)
                    .ThenByDescending(i => i.FolderName, StringComparer.Ordinal)
                    .ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al leer la carpeta de análisis: {ex.Message}");
                result.Warning = "No se pudo leer la carpeta de análisis. Comprueba que existe y que la unidad está disponible.";
            }
            return result;
        }

        public async Task<AppSettingResult> DeleteAsync(string folder)
        {
            try
            {
                var root = Path.GetFullPath(await GetRootFolderAsync()).TrimEnd(Path.DirectorySeparatorChar);
                var target = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);

                // Solo <raíz>\<empresa>\<captura>, con metadata.json: nunca la raíz, una empresa ni nada de fuera
                var companyDir = Path.GetDirectoryName(target);
                var rootOfCompany = companyDir == null ? null : Path.GetDirectoryName(companyDir);
                if (rootOfCompany == null || !string.Equals(rootOfCompany, root, StringComparison.OrdinalIgnoreCase))
                {
                    return AppSettingResult.Fail("Esa carpeta no es una captura de la carpeta de análisis: no se borra.");
                }
                if (!File.Exists(Path.Combine(target, MetadataFile)))
                {
                    return AppSettingResult.Fail("La carpeta no tiene metadata.json: no se borra.");
                }

                Directory.Delete(target, true);
                if (!Directory.EnumerateFileSystemEntries(companyDir!).Any())
                {
                    Directory.Delete(companyDir!);
                }
                return AppSettingResult.Ok();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al borrar la captura: {ex.Message}");
                return AppSettingResult.Fail($"No se pudo borrar la captura: {ex.Message}");
            }
        }

        // ---------------------------------------------------------------- Ficheros

        private static string BuildCsv(List<PriceStatsRow> rows, string[] candleKinds, int[] candleSegments)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(",", Columns.Select(c => c.Name))).Append('\n');
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var date = r.Date.TimeOfDay == TimeSpan.Zero ? r.Date.ToString("yyyy-MM-dd", Inv) : r.Date.ToString("yyyy-MM-ddTHH:mm", Inv);
                sb.Append(string.Join(",", new[]
                {
                    date,
                    N(r.Open), N(r.High), N(r.Low), N(r.Close),
                    r.Volume.ToString(Inv),
                    N(r.TradedValue, 2),
                    N(r.ChangePct), N(r.GapPct), N(r.RangePct), N(r.TrueRange), N(r.Atr14),
                    N(r.Volatility20), N(r.Volatility20Annualized), N(r.RelativeVolume20), N(r.ZScore20),
                    candleKinds[i], candleSegments[i].ToString(Inv)
                })).Append('\n');
            }
            return sb.ToString();
        }

        // Número para metadata.json: redondeado, o null sin datos
        private static JsonNode? J(decimal? value, int decimals = 4) =>
            value.HasValue ? JsonValue.Create(Math.Round(value.Value, decimals, MidpointRounding.AwayFromZero)) : null;

        private static string N(decimal? value, int decimals = 4) =>
            value.HasValue ? Math.Round(value.Value, decimals, MidpointRounding.AwayFromZero).ToString("0.####", Inv) : string.Empty;

        private static JsonObject BuildMetadata(CompanyDetail company, PriceDatasetRequest request, List<PriceStatsRow> rows,
            List<VolumeSegment> segments, List<string> warnings, bool hasImage, DateTime createdAt)
        {
            var isHourly = request.Granularity == ChartGranularity.Hourly;
            string D(DateTime d) => isHourly ? d.ToString("yyyy-MM-ddTHH:mm", Inv) : d.ToString("yyyy-MM-dd", Inv);

            var columns = new JsonArray();
            foreach (var c in Columns)
            {
                columns.Add(new JsonObject { ["name"] = c.Name, ["unit"] = c.Unit, ["description"] = c.Description });
            }
            var warningArray = new JsonArray();
            foreach (var w in warnings)
            {
                warningArray.Add(w);
            }
            var segmentArray = new JsonArray();
            foreach (var s in segments)
            {
                segmentArray.Add(new JsonObject
                {
                    ["number"] = s.Number,
                    ["from"] = D(s.From),
                    ["to"] = D(s.To),
                    ["candles"] = s.Candles,
                    ["change_pct"] = J(s.ChangePct),
                    ["up_value"] = J(s.UpValue, 2),
                    ["down_value"] = J(s.DownValue, 2),
                    ["flat_value"] = J(s.FlatValue, 2),
                    ["up_share_pct"] = J(s.UpSharePct),
                    ["down_share_pct"] = J(s.DownSharePct),
                    ["net_value"] = J(s.NetValue, 2),
                    ["average_value"] = J(s.AverageValue, 2),
                    ["relative_volume"] = J(s.RelativeVolume),
                    // Comparación con el tramo anterior (D21); null en el primero
                    ["vs_previous_average"] = J(s.VsPreviousAverage),
                    ["dominant_side"] = s.DominantSide,
                    ["vs_previous_dominant"] = J(s.VsPreviousDominant)
                });
            }

            return new JsonObject
            {
                ["schema_version"] = SchemaVersion,
                ["source"] = request.Source == DatasetSource.Chart ? "chart" : "dates",
                ["created_at"] = createdAt.ToString("yyyy-MM-ddTHH:mm:ss", Inv),
                ["environment"] = AppEnvironment.Name,
                ["company"] = new JsonObject
                {
                    ["name"] = company.Name,
                    ["ticker"] = company.Ticker,
                    ["currency"] = company.CurrencyCode,
                    ["sector"] = company.Sector
                },
                ["granularity"] = GranularityToken(request.Granularity),
                ["hourly_from_memory"] = isHourly,
                ["requested"] = new JsonObject { ["from"] = D(request.From), ["to"] = D(request.To) },
                ["actual"] = new JsonObject { ["from"] = D(rows[0].Date), ["to"] = D(rows[^1].Date) },
                ["rows"] = rows.Count,
                ["files"] = new JsonObject
                {
                    ["data"] = DataFile,
                    ["readme"] = ReadmeFile,
                    ["image"] = hasImage ? ImageFile : null
                },
                ["csv_format"] = "separador coma, punto decimal, UTF-8 sin BOM, cabecera en la primera fila; celda vacía = sin datos suficientes",
                ["columns"] = columns,
                // Volumen por tramos (RF-10): dinero aproximado (traded_value) por color de vela
                ["cuts_source"] = request.CutsSource ?? "none",
                ["segments"] = segmentArray,
                ["warnings"] = warningArray
            };
        }

        private static string BuildReadme(CompanyDetail company, PriceDatasetRequest request, List<PriceStatsRow> rows,
            List<VolumeSegment> segments, List<string> warnings, bool hasImage)
        {
            var isHourly = request.Granularity == ChartGranularity.Hourly;
            string D(DateTime d) => isHourly ? d.ToString("dd/MM/yyyy HH:mm", Inv) : d.ToString("dd/MM/yyyy", Inv);

            var sb = new StringBuilder();
            sb.Append("# Captura de datos de cotización · ").Append(company.Name).Append(" (").Append(company.Ticker).Append(")\n\n");
            sb.Append("Generada por FINANCEAPP (sección Análisis, «Capturas de datos») el ").Append(DateTime.Now.ToString("dd/MM/yyyy HH:mm", Inv)).Append(".\n\n");
            sb.Append("- **Origen:** ").Append(request.Source == DatasetSource.Chart ? "recorte del gráfico de cotización" : "exportación por fechas").Append('\n');
            sb.Append("- **Temporalidad:** ").Append(GranularityName(request.Granularity)).Append('\n');
            sb.Append("- **Tramo:** del ").Append(D(rows[0].Date)).Append(" al ").Append(D(rows[^1].Date)).Append(" (").Append(rows.Count).Append(" periodos)\n");
            sb.Append("- **Divisa de los precios:** ").Append(company.CurrencyCode).Append('\n');
            if (!string.IsNullOrWhiteSpace(company.Sector))
            {
                sb.Append("- **Sector:** ").Append(company.Sector).Append('\n');
            }
            sb.Append('\n');

            sb.Append("## Ficheros\n\n");
            sb.Append("- `").Append(DataFile).Append("`: una fila por periodo, en orden cronológico.\n");
            sb.Append("- `").Append(MetadataFile).Append("`: los mismos datos de contexto en formato estructurado, con la definición de cada columna y los avisos.\n");
            if (hasImage)
            {
                sb.Append("- `").Append(ImageFile).Append("`: imagen del tramo recortado (precio, volumen y dibujos), con los mismos periodos que el CSV.\n");
            }
            sb.Append('\n');

            sb.Append("## Cómo leer el CSV\n\n");
            sb.Append("Separador coma, punto decimal y UTF-8 sin BOM. La primera fila es la cabecera. Una celda vacía significa que no había periodos anteriores suficientes para esa medida (nunca es 0). ");
            sb.Append("«Cierre anterior» es el del periodo inmediatamente anterior guardado. Las medidas usan hasta 20 periodos anteriores al tramo, que no se incluyen en el fichero.\n\n");

            sb.Append("## Columnas\n\n| Columna | Unidad | Significado |\n|---|---|---|\n");
            foreach (var c in Columns)
            {
                sb.Append("| `").Append(c.Name).Append("` | ").Append(c.Unit).Append(" | ").Append(c.Description).Append(" |\n");
            }

            // Volumen por tramos (RF-10)
            sb.Append("\n## Volumen por tramos\n\n");
            sb.Append(segments.Count > 1
                ? "El recorte está partido en tramos (columna `segment`). "
                : "El recorte forma un solo tramo. ");
            sb.Append("En cada tramo se suma el dinero negociado aproximado (`traded_value`) de las velas verdes (`up`), rojas (`down`) y neutras (`flat`). ");
            sb.Append("El color de la vela es una **aproximación** de la presión compradora o vendedora: no es el volumen real de compras y ventas, que necesitaría el detalle de cada operación.\n\n");
            sb.Append("- **% verde y % rojo:** verde / (verde + rojo) × 100 y rojo / (verde + rojo) × 100; las neutras no cuentan.\n");
            sb.Append("- **Neto:** verde − rojo.\n");
            sb.Append("- **Variación:** cierre de la última vela / cierre anterior a la primera − 1.\n");
            sb.Append("- **Volumen relativo:** media del tramo / media de los 20 periodos anteriores al recorte (los que haya).\n");
            sb.Append("- **Vs. anterior:** volumen medio por vela del tramo / el del tramo anterior.\n");
            sb.Append("- **Lado que manda:** verde si el % verde pasa del 50 %, rojo si no llega.\n");
            sb.Append("- Una celda vacía significa que no hay datos suficientes (nunca 0).\n\n");
            sb.Append("| Tramo | Desde | Hasta | Velas | Variación % | Verde | Rojo | Neutro | % verde | % rojo | Neto | Volumen relativo | Vs. anterior |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (var s in segments)
            {
                sb.Append("| ").Append(s.Number).Append(" | ").Append(D(s.From)).Append(" | ").Append(D(s.To)).Append(" | ").Append(s.Candles)
                  .Append(" | ").Append(N(s.ChangePct, 2)).Append(" | ").Append(N(s.UpValue, 2)).Append(" | ").Append(N(s.DownValue, 2))
                  .Append(" | ").Append(N(s.FlatValue, 2)).Append(" | ").Append(N(s.UpSharePct, 2)).Append(" | ").Append(N(s.DownSharePct, 2))
                  .Append(" | ").Append(N(s.NetValue, 2)).Append(" | ").Append(N(s.RelativeVolume, 2)).Append(" | ").Append(N(s.VsPreviousAverage, 2)).Append(" |\n");
            }
            var comparisons = segments.Skip(1)
                .Select((s, k) => PriceStatsCalculator.DescribeComparison(segments[k], s))
                .Where(c => c != null)
                .ToList();
            if (comparisons.Count > 0)
            {
                sb.Append("\n**Cada tramo frente al anterior:**\n\n");
                foreach (var c in comparisons)
                {
                    sb.Append("- ").Append(c).Append('\n');
                }
            }

            if (warnings.Count > 0)
            {
                sb.Append("\n## Avisos\n\n");
                foreach (var w in warnings)
                {
                    sb.Append("- ").Append(w).Append('\n');
                }
            }
            return sb.ToString();
        }

        private static PriceDatasetInfo? ReadInfo(string captureDir)
        {
            try
            {
                var path = Path.Combine(captureDir, MetadataFile);
                if (!File.Exists(path))
                {
                    return null;
                }

                var node = JsonNode.Parse(File.ReadAllText(path));
                if (node is not JsonObject obj)
                {
                    return null;
                }

                DateTime? Date(JsonNode? n) =>
                    n != null && DateTime.TryParse(n.GetValue<string>(), Inv, DateTimeStyles.None, out var d) ? d : null;

                return new PriceDatasetInfo
                {
                    Folder = captureDir,
                    FolderName = Path.GetFileName(captureDir),
                    Ticker = obj["company"]?["ticker"]?.GetValue<string>() ?? string.Empty,
                    CompanyName = obj["company"]?["name"]?.GetValue<string>() ?? string.Empty,
                    Source = obj["source"]?.GetValue<string>() ?? string.Empty,
                    Granularity = obj["granularity"]?.GetValue<string>() ?? string.Empty,
                    From = Date(obj["actual"]?["from"]),
                    To = Date(obj["actual"]?["to"]),
                    Rows = obj["rows"]?.GetValue<int>() ?? 0,
                    CreatedAt = Date(obj["created_at"]),
                    HasImage = File.Exists(Path.Combine(captureDir, ImageFile))
                };
            }
            catch
            {
                // Un metadata.json roto no impide ver el resto
                return null;
            }
        }

        // ---------------------------------------------------------------- Utilidades

        private static string UniqueFolder(string parent, string baseName)
        {
            var candidate = Path.Combine(parent, baseName);
            var n = 2;
            while (Directory.Exists(candidate) || Directory.Exists(candidate + ".tmp"))
            {
                candidate = Path.Combine(parent, $"{baseName}-{n}");
                n++;
            }
            return candidate;
        }

        /// <summary>Ticker apto como nombre de carpeta de Windows (caracteres no válidos → _)</summary>
        public static string SafeName(string ticker)
        {
            var invalid = Path.GetInvalidFileNameChars().Concat(new[] { '<', '>', ':', '"', '/', '\\', '|', '?', '*' }).ToHashSet();
            var clean = new string((ticker ?? string.Empty).Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray()).TrimEnd('.', ' ');
            return clean.Length == 0 ? "_" : clean.ToUpperInvariant();
        }

        public static string GranularityToken(ChartGranularity granularity) => granularity switch
        {
            ChartGranularity.Daily => "daily",
            ChartGranularity.Weekly => "weekly",
            ChartGranularity.Monthly => "monthly",
            ChartGranularity.Yearly => "yearly",
            ChartGranularity.Hourly => "hourly",
            _ => granularity.ToString().ToLowerInvariant()
        };

        public static string GranularityName(ChartGranularity granularity) => granularity switch
        {
            ChartGranularity.Daily => "Diario",
            ChartGranularity.Weekly => "Semanal",
            ChartGranularity.Monthly => "Mensual",
            ChartGranularity.Yearly => "Anual",
            ChartGranularity.Hourly => "Horas",
            _ => granularity.ToString()
        };

        /// <summary>Nombre en español de un token de metadata.json (para el listado)</summary>
        public static string GranularityName(string token) => token switch
        {
            "daily" => "Diario",
            "weekly" => "Semanal",
            "monthly" => "Mensual",
            "yearly" => "Anual",
            "hourly" => "Horas",
            _ => token
        };
    }
}
