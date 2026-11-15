using System.Collections;
using FINANCEAPP.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FINANCEAPP.Services
{
    /// <summary>Implementación de <see cref="IListExcelExportService"/> (SPEC-20-03)</summary>
    public class ListExcelExportService : IListExcelExportService
    {
        private readonly AppDbContext _context;
        private readonly IExcelFileService _excelFile;
        private readonly IAppSettingsService _appSettings;
        private readonly ILogger<ListExcelExportService> _logger;

        public ListExcelExportService(AppDbContext context, IExcelFileService excelFile, IAppSettingsService appSettings, ILogger<ListExcelExportService> logger)
        {
            _context = context;
            _excelFile = excelFile;
            _appSettings = appSettings;
            _logger = logger;
        }

        public async Task<ExcelExportResult> ExportAsync(ExcelListKind kind, IEnumerable rows, IReadOnlyDictionary<int, object?>? extra = null, string? parentName = null)
        {
            try
            {
                var definition = ListExcelCatalog.Get(kind);
                var items = rows.Cast<object>().ToList();
                if (items.Count == 0)
                {
                    return ExcelExportResult.Fail("No hay filas que exportar.");
                }

                var context = new ExcelExportContext
                {
                    Rows = items,
                    Extra = extra ?? new Dictionary<int, object?>(),
                    Tickers = await LoadTickersAsync(kind)
                };

                // Presupuestos: una hoja de cabeceras y otra de líneas (SPEC-22-02, RF-9)
                var secondaryItems = definition.SecondarySheet != null && definition.SecondaryRows != null
                    ? items.SelectMany(definition.SecondaryRows).ToList()
                    : null;
                var rowCount = items.Count + (secondaryItems?.Count ?? 0);
                var content = await Task.Run(() => secondaryItems == null
                    ? _excelFile.Write(BuildSheet(definition, items, context))
                    : _excelFile.WriteWorkbook(new[] { BuildSheet(definition, items, context), BuildSheet(definition.SecondarySheet!, secondaryItems, context) }));
                var fileName = BuildFileName(definition, parentName);

                if (IsMobile())
                {
                    var cachePath = Path.Combine(AppEnvironment.CacheFolder, fileName);
                    await File.WriteAllBytesAsync(cachePath, content);
                    await Share.Default.RequestAsync(new ShareFileRequest { Title = "Exportar a Excel", File = new ShareFile(cachePath) });
                    return new ExcelExportResult { Success = true, RowCount = rowCount };
                }

                // Sin carpeta alternativa: si la indicada falla, se avisa y no se guarda en otro sitio (SPEC-20-04, RF-3)
                await _appSettings.EnsureExcelSettingsLoadedAsync();
                var folder = _appSettings.GetExcelSettings().EffectiveFolder;
                string path;
                try
                {
                    Directory.CreateDirectory(folder);
                    path = Path.Combine(folder, fileName);
                    await File.WriteAllBytesAsync(path, content);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    _logger.LogError(ex, "Error al escribir en la carpeta de exportación");
                    return ExcelExportResult.Fail($"No se pudo guardar en «{folder}». Revisa la carpeta en Configuración.");
                }

                return new ExcelExportResult { Success = true, FilePath = path, RowCount = rowCount };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al exportar la lista {Kind}", kind);
                return ExcelExportResult.Fail("No se pudo guardar el fichero de Excel.");
            }
        }

        public async Task OpenAsync(string filePath)
        {
            await Launcher.Default.OpenAsync(new OpenFileRequest(Path.GetFileName(filePath), new ReadOnlyFile(filePath)));
        }

        private static ExcelSheetContent BuildSheet(ExcelListDefinition definition, List<object> items, ExcelExportContext context)
        {
            var dateTimeColumns = definition.Columns
                .Select((column, index) => (column, index))
                .Where(c => c.column.Type == ExcelValueType.DateTime)
                .Select(c => c.index)
                .ToHashSet();

            return new ExcelSheetContent
            {
                SheetName = definition.FileName,
                Headers = definition.Columns.Select(c => c.Header).ToList(),
                DateTimeColumns = dateTimeColumns,
                Rows = items.Select(item => definition.Columns.Select(c => c.GetValue(item, context)).ToArray()).ToList()
            };
        }

        private async Task<IReadOnlyDictionary<int, string>> LoadTickersAsync(ExcelListKind kind)
        {
            if (kind != ExcelListKind.Dividends && kind != ExcelListKind.ChartMarks)
            {
                return new Dictionary<int, string>();
            }

            return await _context.CompanyDetails.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Ticker);
        }

        private static string BuildFileName(ExcelListDefinition definition, string? parentName)
        {
            var parent = string.IsNullOrWhiteSpace(parentName) ? string.Empty : "_" + SanitizeFilePart(parentName);
            return $"{definition.FileName}{parent}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
        }

        private static string SanitizeFilePart(string value)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var clean = new string(value.Trim().Select(c => invalid.Contains(c) || char.IsWhiteSpace(c) ? '-' : c).ToArray());
            return clean.Length <= 40 ? clean : clean[..40];
        }

        private static bool IsMobile()
        {
            var platform = DeviceInfo.Current.Platform;
            return platform == DevicePlatform.Android || platform == DevicePlatform.iOS;
        }
    }
}
