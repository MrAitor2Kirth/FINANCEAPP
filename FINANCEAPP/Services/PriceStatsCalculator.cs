using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Una fila de una captura de datos (SPEC-25-01, RF-5): el periodo y su volatilidad. Las medidas son null cuando
    /// no hay periodos anteriores suficientes o el divisor es 0 (nunca 0 en su lugar).
    /// </summary>
    public class PriceStatsRow
    {
        public DateTime Date { get; set; }
        public decimal Open { get; set; }
        public decimal High { get; set; }
        public decimal Low { get; set; }
        public decimal Close { get; set; }
        public long Volume { get; set; }
        public decimal TradedValue { get; set; }
        public decimal? ChangePct { get; set; }
        public decimal? GapPct { get; set; }
        public decimal? RangePct { get; set; }
        public decimal? TrueRange { get; set; }
        public decimal? Atr14 { get; set; }
        public decimal? Volatility20 { get; set; }
        public decimal? Volatility20Annualized { get; set; }
        public decimal? RelativeVolume20 { get; set; }
        public decimal? ZScore20 { get; set; }
    }

    /// <summary>
    /// Fórmulas de volatilidad de un periodo (SPEC-25-01, RF-5; las mismas que <c>get_price_stats</c> de SPEC-23-01).
    /// Clase pura: recibe los periodos en orden cronológico y no lee la base de datos.
    /// </summary>
    public static class PriceStatsCalculator
    {
        public const int AtrWindow = 14;
        public const int StatsWindow = 20;

        /// <summary>
        /// Calcula las filas de los periodos <paramref name="first"/>..<paramref name="last"/> (índices incluidos) usando
        /// los anteriores de la lista como calentamiento
        /// </summary>
        public static List<PriceStatsRow> Compute(IReadOnlyList<PriceHistoryPoint> points, int first, int last, ChartGranularity granularity)
        {
            var rows = new List<PriceStatsRow>();
            if (points.Count == 0 || first < 0 || last >= points.Count || first > last)
            {
                return rows;
            }

            // Variación y rango verdadero de cada periodo (null en el primero de la lista)
            var change = new decimal?[points.Count];
            var trueRange = new decimal?[points.Count];
            for (int i = 1; i < points.Count; i++)
            {
                var prevClose = points[i - 1].Close;
                var p = points[i];
                change[i] = prevClose != 0 ? (p.Close / prevClose - 1m) * 100m : null;
                trueRange[i] = Math.Max(p.High - p.Low, Math.Max(Math.Abs(p.High - prevClose), Math.Abs(p.Low - prevClose)));
            }

            var annualFactor = AnnualizationFactor(granularity);

            for (int i = first; i <= last; i++)
            {
                var p = points[i];
                var row = new PriceStatsRow
                {
                    Date = p.Date,
                    Open = p.Open,
                    High = p.High,
                    Low = p.Low,
                    Close = p.Close,
                    Volume = p.Volume,
                    TradedValue = Math.Round(p.Volume * p.Close, 2),
                    ChangePct = change[i],
                    TrueRange = trueRange[i],
                    RangePct = p.Close != 0 ? (p.High - p.Low) / p.Close * 100m : null
                };

                if (i > 0 && points[i - 1].Close != 0)
                {
                    row.GapPct = (p.Open / points[i - 1].Close - 1m) * 100m;
                }

                // ATR(14): media del rango verdadero de los 14 periodos anteriores (cada uno necesita su cierre anterior)
                if (i - AtrWindow >= 1)
                {
                    var trs = Enumerable.Range(i - AtrWindow, AtrWindow).Select(k => trueRange[k]!.Value).ToList();
                    row.Atr14 = trs.Average();
                }

                // Volatilidad, puntuación z y volumen relativo con los 20 periodos anteriores
                if (i - StatsWindow >= 1)
                {
                    var window = Enumerable.Range(i - StatsWindow, StatsWindow).Select(k => change[k]).ToList();
                    if (window.All(c => c.HasValue))
                    {
                        var values = window.Select(c => c!.Value).ToList();
                        var mean = values.Average();
                        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);
                        var sd = (decimal)Math.Sqrt((double)variance);
                        if (sd != 0)
                        {
                            row.Volatility20 = sd;
                            if (annualFactor.HasValue)
                            {
                                row.Volatility20Annualized = sd * annualFactor.Value;
                            }
                            if (row.ChangePct.HasValue)
                            {
                                row.ZScore20 = (row.ChangePct.Value - mean) / sd;
                            }
                        }
                    }
                }

                if (i - StatsWindow >= 0)
                {
                    var avgVolume = Enumerable.Range(i - StatsWindow, StatsWindow).Average(k => (decimal)points[k].Volume);
                    row.RelativeVolume20 = avgVolume != 0 ? p.Volume / avgVolume : null;
                }

                rows.Add(row);
            }

            return rows;
        }

        /// <summary>√ de los periodos de un año; null en Horas (no se anualiza)</summary>
        public static decimal? AnnualizationFactor(ChartGranularity granularity) => granularity switch
        {
            ChartGranularity.Daily => (decimal)Math.Sqrt(252),
            ChartGranularity.Weekly => (decimal)Math.Sqrt(52),
            ChartGranularity.Monthly => (decimal)Math.Sqrt(12),
            ChartGranularity.Yearly => 1m,
            _ => null
        };
    }
}
