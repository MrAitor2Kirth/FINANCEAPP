namespace FINANCEAPP.Services
{
    /// <summary>
    /// Límites de la imagen del logo (compartidos por la página y el servicio)
    /// </summary>
    public static class AppLogoLimits
    {
        /// <summary>Tamaño máximo del fichero que sube el usuario y de la imagen guardada (2 MB)</summary>
        public const int MaxUploadBytes = 2 * 1024 * 1024;

        /// <summary>Lado mayor máximo, en píxeles, de la imagen procesada</summary>
        public const int MaxSide = 640;

        /// <summary>Lado mayor máximo, en píxeles, de la imagen original que se acepta</summary>
        public const int MaxInputSide = 6000;
    }

    /// <summary>
    /// Servicio de ajustes de la aplicación: logo, país base, modelo de IA y preferencias del gráfico.
    /// </summary>
    public interface IAppSettingsService
    {
        /// <summary>
        /// Se lanza cuando el logo se guarda o se quita
        /// </summary>
        event Action? LogoChanged;

        /// <summary>
        /// Devuelve el logo actual (se lee de la BD una vez y se mantiene en memoria) o null si no hay
        /// </summary>
        Task<AppLogoImage?> GetLogoAsync();

        /// <summary>
        /// Valida y guarda el logo, sustituyendo al anterior
        /// </summary>
        /// <param name="data">Bytes de la imagen (PNG, JPEG o WebP)</param>
        /// <param name="contentType">Tipo de contenido: image/png, image/jpeg o image/webp</param>
        Task<AppSettingResult> SaveLogoAsync(byte[] data, string contentType);

        /// <summary>
        /// Elimina el logo guardado
        /// </summary>
        Task<AppSettingResult> RemoveLogoAsync();

        /// <summary>
        /// Devuelve el código del país base guardado (clave BaseCountryCode) o "ES" si no hay ninguno
        /// </summary>
        Task<string> GetBaseCountryCodeAsync();

        /// <summary>
        /// Guarda el código del país base (SPEC-01-02). La existencia del país la valida quien llama.
        /// </summary>
        Task<AppSettingResult> SaveBaseCountryCodeAsync(string countryCode);

        /// <summary>
        /// Devuelve el modelo de IA para leer facturas (clave AiModel) o el modelo por defecto (SPEC-14-01)
        /// </summary>
        Task<string> GetAiModelAsync();

        /// <summary>
        /// Guarda el modelo de IA (SPEC-14-01). Vacío = volver al modelo por defecto.
        /// </summary>
        Task<AppSettingResult> SaveAiModelAsync(string model);

        /// <summary>
        /// Devuelve las capas opcionales del gráfico de cotización (SPEC-05-01). Sin ajuste guardado, todo apagado.
        /// </summary>
        Task<ChartPreferences> GetChartPreferencesAsync();

        /// <summary>
        /// Guarda las capas opcionales del gráfico de cotización (claves CompanyChart.*)
        /// </summary>
        Task<AppSettingResult> SaveChartPreferencesAsync(ChartPreferences preferences);

        /// <summary>
        /// Devuelve si /companies incluye las empresas vendidas (SPEC-01-11, clave Companies.IncludeSold).
        /// Sin ajuste guardado, false («Cartera actual»).
        /// </summary>
        Task<bool> GetCompaniesIncludeSoldAsync();

        /// <summary>
        /// Guarda la elección «Cartera actual / Incluir vendidas» de /companies (SPEC-01-11)
        /// </summary>
        Task<AppSettingResult> SaveCompaniesIncludeSoldAsync(bool includeSold);

        /// <summary>
        /// Ajustes del JSON para la IA local y de las alertas (SPEC-17-03). Sin ajuste guardado, los valores por defecto.
        /// </summary>
        Task<AiExportSettings> GetAiExportSettingsAsync();

        /// <summary>
        /// Guarda los ajustes del JSON para la IA local y de las alertas (claves AiExport.* y Alerts.*), validados
        /// </summary>
        Task<AppSettingResult> SaveAiExportSettingsAsync(AiExportSettings settings);

        /// <summary>Carpeta de las capturas de datos (SPEC-25-01); sin ajuste guardado, la del entorno</summary>
        Task<AnalysisSettings> GetAnalysisSettingsAsync();

        /// <summary>Guarda la carpeta de las capturas de datos (clave Analysis.Folder; vacía = la del entorno)</summary>
        Task<AppSettingResult> SaveAnalysisSettingsAsync(AnalysisSettings settings);

        /// <summary>Carga en memoria los ajustes de Excel (SPEC-20-04); solo consulta la BD la primera vez</summary>
        Task EnsureExcelSettingsLoadedAsync();

        /// <summary>Copia de los ajustes de Excel en memoria: no consulta la BD</summary>
        ExcelSettings GetExcelSettings();

        /// <summary>Valida y guarda los ajustes de Excel (claves Excel.*)</summary>
        Task<AppSettingResult> SaveExcelSettingsAsync(ExcelSettings settings);

        /// <summary>Ajustes de los presupuestos (SPEC-22-01). Sin ajuste guardado, Automático apagado y sin fechas ni cuenta.</summary>
        Task<BudgetSettings> GetBudgetSettingsAsync();

        /// <summary>Valida y guarda los ajustes de los presupuestos (claves Budgets.*)</summary>
        Task<AppSettingResult> SaveBudgetSettingsAsync(BudgetSettings settings);

        /// <summary>Última generación de movimientos del presupuesto; null si aún no hubo ninguna</summary>
        Task<BudgetRunInfo?> GetBudgetLastRunAsync();

        /// <summary>Guarda la última generación (no abre transacción: se llama dentro de la de la generación)</summary>
        Task<AppSettingResult> SaveBudgetLastRunAsync(BudgetRunInfo run);
    }

    /// <summary>
    /// Carpeta de la sección Análisis, donde se guardan las capturas de datos (SPEC-25-01, RF-2)
    /// </summary>
    public class AnalysisSettings
    {
        /// <summary>Carpeta elegida; vacía = la del entorno</summary>
        public string Folder { get; set; } = string.Empty;

        /// <summary>Carpeta por defecto del entorno (Desarrollo: Documentos\FINANCEAPP\Analisis; Producción: su carpeta Analisis)</summary>
        public static string DefaultFolder => AppEnvironment.AnalysisFolder;

        /// <summary>Carpeta que se usa: la elegida o la del entorno</summary>
        public string EffectiveFolder => string.IsNullOrWhiteSpace(Folder) ? DefaultFolder : Folder.Trim();
    }

    /// <summary>
    /// Ajustes del JSON para la IA local y límites de las alertas (SPEC-17-03, RF-6 y RF-7)
    /// </summary>
    public class AiExportSettings
    {
        /// <summary>Carpeta del JSON; vacía = Documentos\FINANCEAPP\IA</summary>
        public string Folder { get; set; } = string.Empty;

        /// <summary>Días de la serie con todas las columnas</summary>
        public int FullDays { get; set; } = 30;

        /// <summary>Días de la serie compacta (4 columnas), contando los de la serie completa</summary>
        public int CompactDays { get; set; } = 365;

        public decimal MaxCompanyPct { get; set; } = 15m;
        public decimal MaxSectorPct { get; set; } = 35m;
        public decimal MaxForeignPct { get; set; } = 40m;

        /// <summary>Caída máxima de una empresa en 7 días (negativa)</summary>
        public decimal MaxDrop7dPct { get; set; } = -8m;

        public decimal MinLiquidityPct { get; set; } = 5m;
        public int StalePriceDays { get; set; } = 3;

        /// <summary>Carpeta por defecto del entorno: Producción = Documentos\FINANCEAPP-Produccion\IA; Desarrollo = Documentos\FINANCEAPP\IA</summary>
        public static string DefaultFolder => AppEnvironment.AiFolder;

        /// <summary>Carpeta que se usa: la elegida o la de por defecto</summary>
        public string EffectiveFolder => string.IsNullOrWhiteSpace(Folder) ? DefaultFolder : Folder.Trim();

        /// <summary>Ruta completa del JSON</summary>
        public string FilePath => Path.Combine(EffectiveFolder, "cartera-ia.json");
    }

    /// <summary>
    /// Ajustes de exportar e importar en Excel (SPEC-20-04)
    /// </summary>
    public class ExcelSettings
    {
        public bool ExportEnabled { get; set; } = true;

        public bool ImportEnabled { get; set; } = true;

        /// <summary>Carpeta de los ficheros exportados; vacía = Descargas</summary>
        public string Folder { get; set; } = string.Empty;

        /// <summary>Carpeta por defecto: Descargas, también en Producción</summary>
        public static string DefaultFolder => AppEnvironment.ExcelFolder;

        /// <summary>Carpeta que se usa: la indicada o la del entorno</summary>
        public string EffectiveFolder => string.IsNullOrWhiteSpace(Folder) ? DefaultFolder : Folder.Trim();

        /// <summary>Quita espacios y barras finales, sin convertir la raíz de una unidad en una ruta relativa</summary>
        public static string NormalizeFolder(string? folder)
        {
            var clean = folder?.Trim() ?? string.Empty;
            if (clean.Length == 0 || !Path.IsPathFullyQualified(clean))
            {
                return clean;
            }

            var root = Path.GetPathRoot(clean) ?? string.Empty;
            return clean.Length > root.Length ? clean.TrimEnd('\\', '/') : clean;
        }

        /// <summary>Carpeta Descargas del usuario, aunque la haya movido a otra unidad</summary>
        public static string DownloadsFolder
        {
            get
            {
#if WINDOWS
                var downloadsId = new Guid("374DE290-123F-4565-9164-39C4925E467B");
                if (SHGetKnownFolderPath(downloadsId, 0, IntPtr.Zero, out var pointer) == 0)
                {
                    try
                    {
                        var path = System.Runtime.InteropServices.Marshal.PtrToStringUni(pointer);
                        if (!string.IsNullOrEmpty(path))
                        {
                            return path;
                        }
                    }
                    finally
                    {
                        System.Runtime.InteropServices.Marshal.FreeCoTaskMem(pointer);
                    }
                }
#endif
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
        }

#if WINDOWS
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHGetKnownFolderPath(
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStruct)] Guid folderId,
            uint flags,
            IntPtr token,
            out IntPtr path);
#endif
    }

    /// <summary>
    /// Ajustes de los presupuestos de ingresos y gastos (SPEC-22-01, RF-6)
    /// </summary>
    public class BudgetSettings
    {
        /// <summary>Si está activo, los movimientos pendientes se generan al abrir la app</summary>
        public bool Automatic { get; set; }

        /// <summary>No se genera nada antes de esta fecha; sin ella no se genera nada</summary>
        public DateTime? DateFrom { get; set; }

        /// <summary>No se genera nada después de esta fecha; vacía = sin límite</summary>
        public DateTime? DateTo { get; set; }

        /// <summary>Cuenta de las líneas que no indican la suya (SPEC-19-01: por Id)</summary>
        public int? DefaultAccountId { get; set; }
    }

    /// <summary>
    /// Resultado de la última generación de movimientos del presupuesto (SPEC-22-01, RF-10)
    /// </summary>
    public class BudgetRunInfo
    {
        public DateTime At { get; set; }
        public int Created { get; set; }
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>
    /// Capas opcionales del gráfico de cotización que se recuerdan entre sesiones (SPEC-05-01)
    /// </summary>
    public class ChartPreferences
    {
        /// <summary>Línea de precio medio de compra y resumen de resultado</summary>
        public bool ShowAverage { get; set; }

        /// <summary>Velas japonesas en lugar de línea de cierre</summary>
        public bool ShowCandles { get; set; }

        /// <summary>Barras de volumen bajo el gráfico</summary>
        public bool ShowVolume { get; set; }

        /// <summary>Marcas temporales del usuario (SPEC-05-03); activada por defecto</summary>
        public bool ShowMarks { get; set; } = true;

        /// <summary>Líneas dibujadas por el usuario (SPEC-05-03, RF-14); activada por defecto</summary>
        public bool ShowDrawings { get; set; } = true;

        /// <summary>Parte de la altura para el volumen, en % (SPEC-05-03, RF-28): de 10 a 60, por defecto 24</summary>
        public int VolumeShare { get; set; } = ChartPreferences.DefaultVolumeShare;

        public const int DefaultVolumeShare = 24;
        public const int MinVolumeShare = 10;
        public const int MaxVolumeShare = 60;

        /// <summary>Deja el reparto dentro de sus límites</summary>
        public static int ClampVolumeShare(int share) => Math.Clamp(share, MinVolumeShare, MaxVolumeShare);
    }

    /// <summary>
    /// Imagen del logo en memoria
    /// </summary>
    public class AppLogoImage
    {
        /// <summary>Tipo de contenido de la imagen</summary>
        public string ContentType { get; init; } = string.Empty;

        /// <summary>Bytes de la imagen</summary>
        public byte[] Data { get; init; } = Array.Empty<byte>();

        /// <summary>Imagen como URI de datos, lista para usar en un src</summary>
        public string DataUri { get; init; } = string.Empty;
    }

    /// <summary>
    /// Resultado de guardar o quitar un ajuste
    /// </summary>
    public class AppSettingResult
    {
        /// <summary>Indica si la operación se realizó correctamente</summary>
        public bool Success { get; set; }

        /// <summary>Mensaje de error en español cuando Success es false</summary>
        public string ErrorMessage { get; set; } = string.Empty;

        public static AppSettingResult Ok() => new() { Success = true };

        public static AppSettingResult Fail(string message) =>
            new() { Success = false, ErrorMessage = message };
    }
}
