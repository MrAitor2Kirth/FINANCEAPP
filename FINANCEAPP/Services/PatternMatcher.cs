using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>Lo que se compara de un patrón (SPEC-25-02): forma, filtros y sus márgenes</summary>
    public sealed class PatternProfile
    {
        public IReadOnlyList<decimal> Closes { get; init; } = Array.Empty<decimal>();

        /// <summary>Posición (desde 0) de la primera vela de cada tramo nuevo de volumen</summary>
        public IReadOnlyList<int> CutOffsets { get; init; } = Array.Empty<int>();

        /// <summary>% verde de cada tramo del patrón</summary>
        public IReadOnlyList<decimal?> SegmentUpShares { get; init; } = Array.Empty<decimal?>();

        public decimal? RelativeVolume { get; init; }
        public decimal? Volatility20 { get; init; }
        public decimal VolumeFactor { get; init; } = ChartPatternRules.DefaultVolumeFactor;
        public decimal VolatilityFactor { get; init; } = ChartPatternRules.DefaultVolatilityFactor;
        public decimal SegmentMarginPts { get; init; } = ChartPatternRules.DefaultSegmentMarginPts;
    }

    /// <summary>Serie preparada una vez (volatilidad y sumas de volumen) para recorrerla sin recalcular</summary>
    public sealed class PatternSeries
    {
        public IReadOnlyList<PriceHistoryPoint> Points { get; init; } = Array.Empty<PriceHistoryPoint>();
        internal decimal?[] Volatility { get; init; } = Array.Empty<decimal?>();
        internal decimal[] TradedPrefix { get; init; } = Array.Empty<decimal>();
    }

    /// <summary>Resultado de comparar un tramo con un patrón</summary>
    public sealed class PatternMatch
    {
        public int First { get; init; }
        public int Last { get; init; }
        public decimal Score { get; init; }
    }

    /// <summary>Estado de la simulación de una señal tras aplicar velas nuevas</summary>
    public sealed class SimulationStep
    {
        public DateTime LastDate { get; set; }
        public decimal LastClose { get; set; }
        public int CandlesElapsed { get; set; }
        public decimal ResultPct { get; set; }
        public string? CloseReason { get; set; }
    }

    /// <summary>
    /// Cálculos de los patrones (SPEC-25-02): nota de parecido, filtros, calibración y simulación. Clase pura: no lee la base
    /// de datos. Volumen y volatilidad salen de <see cref="PriceStatsCalculator"/>, como en las capturas.
    /// </summary>
    public static class PatternMatcher
    {
        /// <summary>Velas anteriores al tramo que hacen falta para el volumen relativo y la volatilidad</summary>
        public const int Warmup = PriceStatsCalculator.StatsWindow;

        /// <summary>Solo velas cerradas (D14): diario, anteriores a hoy; semanal, semanas cuyo domingo ya pasó</summary>
        public static List<PriceHistoryPoint> ClosedCandles(IEnumerable<PriceHistoryPoint> points, string granularity, DateTime today)
        {
            var limit = granularity == ChartPatternRules.Weekly ? today.Date.AddDays(-7) : today.Date.AddDays(-1);
            return points.Where(p => p.Date.Date <= limit && p.Close > 0).ToList();
        }

        public static PatternSeries Prepare(IReadOnlyList<PriceHistoryPoint> points, ChartGranularity granularity)
        {
            var volatility = new decimal?[points.Count];
            if (points.Count > 0)
            {
                var rows = PriceStatsCalculator.Compute(points, 0, points.Count - 1, granularity);
                for (int i = 0; i < rows.Count; i++)
                {
                    volatility[i] = rows[i].Volatility20;
                }
            }

            var prefix = new decimal[points.Count + 1];
            for (int i = 0; i < points.Count; i++)
            {
                prefix[i + 1] = prefix[i] + PriceStatsCalculator.TradedValueOf(points[i]);
            }

            return new PatternSeries { Points = points, Volatility = volatility, TradedPrefix = prefix };
        }

        /// <summary>Volumen relativo del tramo: dinero medio por vela del tramo ÷ el de las 20 velas anteriores (las que haya)</summary>
        public static decimal? RelativeVolume(PatternSeries series, int first, int last)
        {
            int warmFrom = Math.Max(0, first - Warmup);
            if (first - warmFrom < 1)
            {
                return null;
            }
            var warmAverage = (series.TradedPrefix[first] - series.TradedPrefix[warmFrom]) / (first - warmFrom);
            if (warmAverage == 0)
            {
                return null;
            }
            var average = (series.TradedPrefix[last + 1] - series.TradedPrefix[first]) / (last - first + 1);
            return average / warmAverage;
        }

        public static decimal? Volatility(PatternSeries series, int last) => series.Volatility[last];

        /// <summary>
        /// Nota de parecido 0–100: correlación de Pearson de los dos tramos (que ya los pone a la misma escala) × 100, con
        /// mínimo 0. Null si los tramos no miden lo mismo o alguno es plano.
        /// </summary>
        public static decimal? Score(IReadOnlyList<decimal> pattern, IReadOnlyList<decimal> window)
        {
            int n = pattern.Count;
            if (n < 2 || window.Count != n)
            {
                return null;
            }

            double meanP = 0, meanW = 0;
            for (int i = 0; i < n; i++)
            {
                meanP += (double)pattern[i];
                meanW += (double)window[i];
            }
            meanP /= n;
            meanW /= n;

            double cov = 0, varP = 0, varW = 0;
            for (int i = 0; i < n; i++)
            {
                double dp = (double)pattern[i] - meanP, dw = (double)window[i] - meanW;
                cov += dp * dw;
                varP += dp * dp;
                varW += dw * dw;
            }
            if (varP <= 0 || varW <= 0)
            {
                return null;
            }

            var r = cov / Math.Sqrt(varP * varW);
            return Math.Round((decimal)Math.Max(0, r) * 100m, 1, MidpointRounding.AwayFromZero);
        }

        /// <summary>% verde de cada tramo de <paramref name="first"/>..<paramref name="last"/> partido en las posiciones dadas</summary>
        public static List<decimal?> SegmentUpShares(IReadOnlyList<PriceHistoryPoint> points, int first, int last, IReadOnlyList<int> cutOffsets)
        {
            var cuts = cutOffsets.Select(o => first + o).Where(c => c > first && c <= last).ToList();
            return PriceStatsCalculator.ComputeVolumeSegments(points, first, last, cuts).Select(s => s.UpSharePct).ToList();
        }

        /// <summary>
        /// Compara el tramo que acaba en <paramref name="last"/> con el patrón: filtros previos (volumen, volatilidad y % verde
        /// por tramo, cada uno solo si el patrón tiene el dato) y nota. Null si no hay velas suficientes o no pasa un filtro.
        /// </summary>
        public static PatternMatch? Evaluate(PatternProfile profile, PatternSeries series, int last)
        {
            int n = profile.Closes.Count;
            int first = last - n + 1;
            if (n < 2 || first < Warmup || last >= series.Points.Count)
            {
                return null;
            }

            if (profile.RelativeVolume is decimal patternVolume && patternVolume > 0)
            {
                if (RelativeVolume(series, first, last) is not decimal volume || !WithinFactor(volume, patternVolume, profile.VolumeFactor))
                {
                    return null;
                }
            }

            if (profile.Volatility20 is decimal patternVolatility && patternVolatility > 0)
            {
                if (Volatility(series, last) is not decimal volatility || !WithinFactor(volatility, patternVolatility, profile.VolatilityFactor))
                {
                    return null;
                }
            }

            if (profile.SegmentUpShares.Any(s => s.HasValue))
            {
                var shares = SegmentUpShares(series.Points, first, last, profile.CutOffsets);
                for (int k = 0; k < profile.SegmentUpShares.Count && k < shares.Count; k++)
                {
                    if (profile.SegmentUpShares[k] is decimal expected && shares[k] is decimal actual
                        && Math.Abs(actual - expected) > profile.SegmentMarginPts)
                    {
                        return null;
                    }
                }
            }

            var window = new decimal[n];
            for (int i = 0; i < n; i++)
            {
                window[i] = series.Points[first + i].Close;
            }
            return Score(profile.Closes, window) is decimal score ? new PatternMatch { First = first, Last = last, Score = score } : null;
        }

        private static bool WithinFactor(decimal value, decimal reference, decimal factor)
        {
            factor = Math.Max(1m, factor);
            return value >= reference / factor && value <= reference * factor;
        }

        /// <summary>
        /// Los <paramref name="count"/> mejores tramos de la serie sin solaparse entre sí ni con las fechas excluidas
        /// (las del propio patrón en su valor de origen)
        /// </summary>
        public static List<PatternMatch> BestMatches(PatternProfile profile, PatternSeries series, int count, DateTime? excludeFrom = null, DateTime? excludeTo = null)
        {
            var all = new List<PatternMatch>();
            for (int last = profile.Closes.Count - 1 + Warmup; last < series.Points.Count; last++)
            {
                var match = Evaluate(profile, series, last);
                if (match == null || Overlaps(series, match, excludeFrom, excludeTo))
                {
                    continue;
                }
                all.Add(match);
            }

            var chosen = new List<PatternMatch>();
            foreach (var match in all.OrderByDescending(m => m.Score))
            {
                if (chosen.All(c => match.Last < c.First || match.First > c.Last))
                {
                    chosen.Add(match);
                    if (chosen.Count == count)
                    {
                        break;
                    }
                }
            }
            return chosen;
        }

        public static bool Overlaps(PatternSeries series, PatternMatch match, DateTime? from, DateTime? to) =>
            from.HasValue && to.HasValue
            && series.Points[match.First].Date.Date <= to.Value.Date
            && series.Points[match.Last].Date.Date >= from.Value.Date;

        /// <summary>Resultado en % de una señal con un cierre: (cierre ÷ entrada − 1) × 100, con el signo cambiado en Venta (D13)</summary>
        public static decimal ResultPct(string direction, decimal entry, decimal close)
        {
            if (entry == 0)
            {
                return 0;
            }
            var pct = (close / entry - 1m) * 100m;
            return direction == ChartPatternRules.Sell ? -pct : pct;
        }

        /// <summary>Resultado en dinero: importe × resultado % − 2 × comisión (entrada y salida)</summary>
        public static decimal ResultAmount(decimal amount, decimal resultPct, decimal commission) =>
            Math.Round(amount * resultPct / 100m - 2m * commission, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Avanza una señal abierta con las velas cerradas posteriores a su última vela: con el cierre de cada una se comprueba
        /// objetivo, pérdida máxima y plazo, en ese orden, y se para en la primera que cierra la señal
        /// </summary>
        public static SimulationStep Advance(PatternSignal signal, IEnumerable<PriceHistoryPoint> newCandles)
        {
            var step = new SimulationStep
            {
                LastDate = signal.LastDate,
                LastClose = signal.LastClose,
                CandlesElapsed = signal.CandlesElapsed,
                ResultPct = signal.ResultPct
            };

            foreach (var candle in newCandles.Where(c => c.Date.Date > signal.LastDate.Date && c.Close > 0).OrderBy(c => c.Date))
            {
                step.LastDate = candle.Date.Date;
                step.LastClose = candle.Close;
                step.CandlesElapsed++;
                step.ResultPct = ResultPct(signal.Direction, signal.EntryPrice, candle.Close);

                if (step.ResultPct >= signal.TargetPct)
                {
                    step.CloseReason = ChartPatternRules.ReasonTarget;
                }
                else if (step.ResultPct <= -signal.StopPct)
                {
                    step.CloseReason = ChartPatternRules.ReasonStop;
                }
                else if (step.CandlesElapsed >= signal.MaxCandles)
                {
                    step.CloseReason = ChartPatternRules.ReasonTerm;
                }

                if (step.CloseReason != null)
                {
                    break;
                }
            }
            return step;
        }

        /// <summary>
        /// Puntos de una polilínea SVG del tramo (presentación): cierres escalados a <paramref name="width"/> × <paramref name="height"/>
        /// </summary>
        public static string Polyline(IReadOnlyList<decimal> closes, int width = 120, int height = 40)
        {
            if (closes.Count < 2)
            {
                return string.Empty;
            }
            var min = closes.Min();
            var max = closes.Max();
            var range = max - min;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var parts = new List<string>(closes.Count);
            for (int i = 0; i < closes.Count; i++)
            {
                var x = (decimal)width * i / (closes.Count - 1);
                var y = range == 0 ? height / 2m : height - (closes[i] - min) / range * height;
                parts.Add(Math.Round(x, 1).ToString(culture) + "," + Math.Round(y, 1).ToString(culture));
            }
            return string.Join(" ", parts);
        }
    }
}
