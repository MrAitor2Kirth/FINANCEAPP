using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Política monetaria (SPEC-24-01): descarga de las series oficiales, resúmenes por zona, series de las fichas,
    /// comparación y avisos. Los métodos públicos usan la puerta <see cref="DbAccessGate"/> (no llamarlos dentro de
    /// ella), salvo <see cref="GetComparisonPointsAsync"/>, que usa el gráfico de cotización con su propio semáforo.
    /// </summary>
    public interface IMonetaryPolicyService
    {
        /// <summary>Resumen de todas las zonas: último valor, variaciones, fase, errores y avisos sin ver</summary>
        Task<MacroOverview> GetOverviewAsync();

        /// <summary>Puntos de un indicador ordenados por fecha (la prima, calculada con los dos bonos)</summary>
        Task<List<MacroValue>> GetIndicatorSeriesAsync(string indicatorKey);

        /// <summary>
        /// Puntos de un indicador como cierres (en la unidad de pantalla) para <see cref="ChartComparison.Align"/>.
        /// Sin puerta: lo llama el gráfico de cotización dentro de su semáforo.
        /// </summary>
        Task<List<PriceHistoryPoint>> GetComparisonPointsAsync(string indicatorKey);

        /// <summary>Si toca la actualización automática (hay clave y pasaron más de 24 h)</summary>
        Task<bool> IsRefreshDueAsync();

        /// <summary>
        /// Descarga en secuencia (fuera de la BD) las series, guarda cada una al terminar y evalúa los avisos. Sin
        /// <paramref name="force"/>, no hace nada si no pasaron 24 h. Nunca incluye la clave en los errores.
        /// </summary>
        Task<MacroRefreshSummary> RefreshAsync(bool force, IProgress<MacroRefreshProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Avisos del más reciente al más antiguo; con <paramref name="take"/>, solo esos</summary>
        Task<List<MacroAlert>> GetAlertsAsync(bool onlyUnseen, int? take = null);

        /// <summary>Marca o desmarca un aviso como visto</summary>
        Task SetSeenAsync(int alertId, bool seen);

        /// <summary>Umbrales de los avisos y banda de «Estable»</summary>
        Task<MacroSettings> GetSettingsAsync();

        /// <summary>Valida y guarda los umbrales y la banda</summary>
        Task<AppSettingResult> SaveSettingsAsync(MacroSettings settings);

        /// <summary>Serie de la fuente de cada indicador descargable (sustituida o la del catálogo)</summary>
        Task<Dictionary<string, string>> GetSeriesIdsAsync();

        /// <summary>
        /// Cambia la serie de la fuente de un indicador (vacío = la del catálogo). Si cambia, borra sus datos guardados
        /// en una transacción para volver a descargarla entera (los avisos se conservan).
        /// </summary>
        Task<AppSettingResult> ChangeSeriesAsync(string indicatorKey, string? seriesId);

        /// <summary>Comprueba una clave de FRED con una consulta mínima (no la guarda)</summary>
        Task<AppSettingResult> TestKeyAsync(string key);
    }

    /// <summary>Resumen de todas las zonas</summary>
    public class MacroOverview
    {
        public bool HasKey { get; set; }
        public DateTime? LastUpdate { get; set; }
        public int UnseenAlerts { get; set; }
        public MacroSettings Settings { get; set; } = new();
        public List<MacroZoneOverview> Zones { get; set; } = new();

        /// <summary>Si hay algún dato guardado</summary>
        public bool HasData => Zones.Any(z => z.Indicators.Any(i => i.HasData));

        /// <summary>Línea de fases de Inicio: «Fed: contracción (QT) · BCE: estable · BoJ: expansión (QE)»</summary>
        public string PhaseLine => string.Join(" · ", Zones
            .Where(z => z.Balance is { Phase: not null })
            .Select(z => $"{z.Zone.ShortName}: {z.Balance!.PhaseText}"));
    }

    /// <summary>Resumen de una zona</summary>
    public class MacroZoneOverview
    {
        public MacroZone Zone { get; init; } = null!;
        public List<MacroIndicatorSummary> Indicators { get; init; } = new();
        public MacroIndicatorSummary? Balance => Indicators.FirstOrDefault(i => i.Indicator.Kind == MacroIndicatorKind.Balance);
    }

    /// <summary>Progreso de la actualización (indicador en curso)</summary>
    public class MacroRefreshProgress
    {
        public int Done { get; init; }
        public int Total { get; init; }
        public string Name { get; init; } = string.Empty;
    }

    /// <summary>Resultado de la actualización</summary>
    public class MacroRefreshSummary
    {
        /// <summary>No hay clave de FRED: no se descargó nada</summary>
        public bool MissingKey { get; set; }

        /// <summary>No tocaba (menos de 24 h desde la última)</summary>
        public bool Skipped { get; set; }

        public bool Cancelled { get; set; }
        public int Attempted { get; set; }
        public int Updated { get; set; }
        public int NewAlerts { get; set; }

        /// <summary>Errores por indicador («Balance de la Fed: …»), sin la clave</summary>
        public List<string> Errors { get; set; } = new();
    }
}
