namespace FINANCEAPP.Services
{
    /// <summary>
    /// Literales y valores por defecto de los patrones del gráfico (SPEC-25-02). Se comparan con ==: respeta tildes y mayúsculas.
    /// </summary>
    public static class ChartPatternRules
    {
        public const string Buy = "Compra";
        public const string Sell = "Venta";

        public const string Open = "Abierta";
        public const string Closed = "Cerrada";

        public const string ReasonTarget = "Objetivo";
        public const string ReasonStop = "Pérdida máxima";
        public const string ReasonTerm = "Plazo";
        public const string ReasonPatternDeleted = "Patrón borrado";
        public const string ReasonNoData = "Sin datos";

        public const string Daily = "daily";
        public const string Weekly = "weekly";

        public const int MinCandles = 10;
        public const int CalibrationResults = 5;
        public const int HomeClosedDays = 7;

        /// <summary>Años de histórico que se bajan la primera vez para los símbolos de las listas (D19)</summary>
        public static int SymbolHistoryYears => AppPlatform.IsAndroid ? 2 : 10;

        public const decimal DefaultAmount = 1000m;
        public const decimal DefaultCommission = 0m;
        public const decimal DefaultTargetPct = 10m;
        public const decimal DefaultStopPct = 5m;
        public const int DefaultMaxCandles = 20;
        public const decimal DefaultVolumeFactor = 2m;
        public const decimal DefaultVolatilityFactor = 1.5m;
        public const decimal DefaultSegmentMarginPts = 15m;

        public static readonly string[] Directions = { Buy, Sell };
        public static readonly string[] CloseReasons = { ReasonTarget, ReasonStop, ReasonTerm, ReasonPatternDeleted, ReasonNoData };

        public static bool IsSupportedGranularity(string? token) => token == Daily || token == Weekly;

        public static ChartGranularity ToGranularity(string token) => token == Weekly ? ChartGranularity.Weekly : ChartGranularity.Daily;

        public static string GranularityName(string token) => token == Weekly ? "Semanal" : "Diario";
    }
}
