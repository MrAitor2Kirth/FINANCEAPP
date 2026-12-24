using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Patrones del gráfico y sus señales simuladas (SPEC-25-02). Cada método público pasa por <see cref="DbAccessGate"/>
    /// (comparte el DbContext con Inicio): no se llama uno dentro de otro. La app nunca opera: las señales no tocan la cartera.
    /// </summary>
    public interface IChartPatternService
    {
        /// <summary>Patrones con el resumen de sus señales cerradas</summary>
        Task<List<PatternListItem>> GetPatternsAsync();

        /// <summary>Comprueba una captura antes de marcarla como patrón (temporalidad, velas, si ya lo es)</summary>
        Task<PatternCaptureCheck> InspectCaptureAsync(string captureFolder);

        /// <summary>Copia a la base el tramo de una captura y crea el patrón con los ajustes dados (sin umbral)</summary>
        Task<PatternResult> CreateFromCaptureAsync(string captureFolder, ChartPattern settings);

        /// <summary>Cambia nombre, dirección, importe, comisión, objetivo, pérdida máxima, plazo, márgenes y umbral</summary>
        Task<PatternResult> UpdateAsync(ChartPattern edited);

        Task<PatternResult> SetPausedAsync(int patternId, bool paused);

        /// <summary>Borra el patrón y sus velas; conserva sus señales y cierra las abiertas como «Patrón borrado» (D17)</summary>
        Task<PatternResult> DeleteAsync(int patternId);

        /// <summary>Los 5 tramos del histórico que más se parecen al patrón (descarga lo que falte de las listas, D19)</summary>
        Task<PatternCalibration> CalibrateAsync(int patternId, IProgress<string>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Busca los patrones en el tramo más reciente de cada valor y avanza las señales abiertas (RF-7, RF-8)</summary>
        Task<PatternSearchResult> SearchAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Todas las señales, las abiertas primero</summary>
        Task<List<PatternSignal>> GetSignalsAsync();

        /// <summary>Señales abiertas y cerradas en los últimos 7 días, para Inicio (sin buscar ni descargar)</summary>
        Task<List<PatternSignal>> GetHomeSignalsAsync();

        /// <summary>Cambia importe y comisión de una señal abierta y recalcula su resultado</summary>
        Task<PatternResult> UpdateSignalAsync(int signalId, decimal amount, decimal commission);

        Task<PatternResult> DeleteSignalAsync(int signalId);

        /// <summary>Nombre del patrón que sale de esa carpeta de captura, o null</summary>
        Task<string?> GetPatternNameForCaptureAsync(string captureFolder);

        /// <summary>Hay algún patrón activo y calibrado (para buscar tras actualizar precios)</summary>
        Task<bool> HasActivePatternsAsync();
    }

    public class PatternResult
    {
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public int Id { get; set; }

        public static PatternResult Ok(int id = 0) => new() { Success = true, Id = id };
        public static PatternResult Fail(string message) => new() { ErrorMessage = message };
    }

    public class PatternListItem
    {
        public ChartPattern Pattern { get; set; } = new();
        public string Polyline { get; set; } = string.Empty;
        public bool HasImage { get; set; }
        public string? ImagePath { get; set; }
        public int OpenSignals { get; set; }
        public int ClosedSignals { get; set; }

        /// <summary>% de señales cerradas con resultado en dinero mayor que 0; null sin cerradas</summary>
        public decimal? HitRatePct { get; set; }

        public decimal? AverageResultPct { get; set; }

        /// <summary>Suma del resultado convertida a la divisa base con el tipo actual (D18)</summary>
        public decimal TotalConverted { get; set; }

        public string BaseCurrency { get; set; } = CurrencyFormatter.DefaultCurrency;

        /// <summary>Hay señales en otra divisa: la suma es aproximada</summary>
        public bool IsApproximate { get; set; }

        /// <summary>Sumas que no se pudieron convertir (sin tipo de cambio), por divisa</summary>
        public Dictionary<string, decimal> Unconverted { get; set; } = new();

        /// <summary>Filtros que no se aplican porque el patrón no tiene el dato</summary>
        public List<string> SkippedFilters { get; set; } = new();
    }

    public class PatternCaptureCheck
    {
        public bool CanUse { get; set; }
        public string? Error { get; set; }
        public string Ticker { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Granularity { get; set; } = string.Empty;
        public int Candles { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public string SuggestedName { get; set; } = string.Empty;
        public string? ExistingPatternName { get; set; }
    }

    public class PatternCalibrationItem
    {
        public string ValueName { get; set; } = string.Empty;
        public string Symbol { get; set; } = string.Empty;
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public decimal Score { get; set; }
        public string Polyline { get; set; } = string.Empty;
    }

    public class PatternCalibration
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string PatternPolyline { get; set; } = string.Empty;
        public List<PatternCalibrationItem> Items { get; set; } = new();

        /// <summary>Nota del 5.º tramo (o del último que haya): umbral propuesto</summary>
        public decimal? ProposedThreshold { get; set; }

        public int ValuesExamined { get; set; }
        public List<string> Warnings { get; set; } = new();
    }

    public class PatternSearchResult
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public int NewSignals { get; set; }
        public int ClosedSignals { get; set; }
        public int ValuesExamined { get; set; }
        public List<string> Warnings { get; set; } = new();
    }
}
