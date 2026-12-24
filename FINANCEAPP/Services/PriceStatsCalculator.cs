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
    /// Un tramo del recorte con su volumen por color de vela (SPEC-25-01, RF-10). El volumen es dinero aproximado
    /// (traded_value, como las barras del gráfico). Null = sin datos suficientes, nunca 0 en su lugar.
    /// </summary>
    public class VolumeSegment
    {
        public int Number { get; set; }
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int Candles { get; set; }

        /// <summary>Cierre de la última vela / cierre anterior a la primera − 1, en %</summary>
        public decimal? ChangePct { get; set; }

        public decimal UpValue { get; set; }
        public decimal DownValue { get; set; }
        public decimal FlatValue { get; set; }

        /// <summary>Verde / (verde + rojo) × 100; los neutros no cuentan</summary>
        public decimal? UpSharePct { get; set; }

        /// <summary>Rojo / (verde + rojo) × 100 (D21)</summary>
        public decimal? DownSharePct { get; set; }

        /// <summary>Volumen medio por vela del tramo (verde + rojo + neutro)</summary>
        public decimal AverageValue { get; set; }

        /// <summary>Volumen medio por vela frente al del tramo anterior; null en el primero (D21)</summary>
        public decimal? VsPreviousAverage { get; set; }

        /// <summary>Lado que manda: «up» si el % verde pasa del 50 %, «down» si no llega; null si es 50 % o no hay volumen</summary>
        public string? DominantSide { get; set; }

        /// <summary>Volumen del lado que manda frente al del lado que manda del tramo anterior (D21)</summary>
        public decimal? VsPreviousDominant { get; set; }

        public decimal NetValue { get; set; }

        /// <summary>Media del tramo / media de los 20 periodos anteriores al recorte</summary>
        public decimal? RelativeVolume { get; set; }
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
                    TradedValue = TradedValueOf(p),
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

        // ---------------------------------------------------------------- Volumen por tramos (RF-10, cambio 24/12/2026)

        public const int MaxSegments = 6;
        public const int MinSegmentCandles = 2;

        /// <summary>Color de la vela, como las barras de volumen del gráfico: «up», «down» o «flat» (cierre = apertura)</summary>
        public static string CandleKind(decimal open, decimal close) => close > open ? "up" : close < open ? "down" : "flat";

        /// <summary>
        /// Dinero negociado aproximado de un periodo, el mismo que pintan las barras de volumen: el que trae el histórico
        /// (en semanal, mensual y anual, la suma de acciones × cierre de cada sesión) o, si no lo trae, volumen × cierre
        /// </summary>
        public static decimal TradedValueOf(PriceHistoryPoint p) => Math.Round(p.TradedValue != 0 ? p.TradedValue : p.Volume * p.Close, 2);

        /// <summary>
        /// Corte propuesto en el giro del tramo <paramref name="first"/>..<paramref name="last"/>: el máximo o el mínimo que
        /// no está en los extremos (con los dos dentro, el que más se aleja del precio de partida). Devuelve el índice de la
        /// primera vela del segundo tramo, o null si el tramo solo sube o solo baja o el corte dejaría un tramo corto.
        /// </summary>
        public static int? ProposeCut(IReadOnlyList<PriceHistoryPoint> points, int first, int last)
        {
            if (first < 0 || last >= points.Count || last - first + 1 < MinSegmentCandles * 2)
            {
                return null;
            }

            int maxIndex = first, minIndex = first;
            for (int i = first; i <= last; i++)
            {
                if (points[i].High > points[maxIndex].High)
                {
                    maxIndex = i;
                }
                if (points[i].Low < points[minIndex].Low)
                {
                    minIndex = i;
                }
            }

            var start = first > 0 ? points[first - 1].Close : points[first].Open;
            var candidates = new List<(int Index, decimal Distance)>();
            if (maxIndex > first && maxIndex < last)
            {
                candidates.Add((maxIndex, Math.Abs(points[maxIndex].High - start)));
            }
            if (minIndex > first && minIndex < last)
            {
                candidates.Add((minIndex, Math.Abs(points[minIndex].Low - start)));
            }

            foreach (var pivot in candidates.OrderByDescending(c => c.Distance).Select(c => c.Index))
            {
                // El giro queda en el primer tramo; si el segundo quedara corto, el giro abre el segundo
                foreach (var cut in new[] { pivot + 1, pivot })
                {
                    if (ValidateCuts(first, last, new[] { cut }) == null)
                    {
                        return cut;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Comprueba los cortes (índice de la primera vela de cada tramo nuevo): dentro del tramo, sin repetir, como mucho
        /// <see cref="MaxSegments"/> tramos y cada uno con al menos <see cref="MinSegmentCandles"/> velas. Null si están bien.
        /// </summary>
        public static string? ValidateCuts(int first, int last, IReadOnlyList<int> cuts)
        {
            var sorted = cuts.Distinct().OrderBy(c => c).ToList();
            if (sorted.Count != cuts.Count)
            {
                return "Hay dos cortes en el mismo sitio.";
            }
            if (sorted.Any(c => c <= first || c > last))
            {
                return "Los cortes tienen que estar dentro del tramo recortado.";
            }
            if (sorted.Count + 1 > MaxSegments)
            {
                return $"Como mucho {MaxSegments} tramos.";
            }

            var bounds = new List<int> { first };
            bounds.AddRange(sorted);
            bounds.Add(last + 1);
            for (int k = 0; k < bounds.Count - 1; k++)
            {
                if (bounds[k + 1] - bounds[k] < MinSegmentCandles)
                {
                    return $"Cada tramo necesita al menos {MinSegmentCandles} velas.";
                }
            }
            return null;
        }

        /// <summary>
        /// Volumen verde, rojo y neutro de cada tramo del recorte <paramref name="first"/>..<paramref name="last"/> partido por
        /// <paramref name="cuts"/> (ya validados). El volumen relativo compara la media de cada tramo con la de los
        /// <see cref="StatsWindow"/> periodos anteriores al recorte (los que haya).
        /// </summary>
        public static List<VolumeSegment> ComputeVolumeSegments(IReadOnlyList<PriceHistoryPoint> points, int first, int last, IReadOnlyList<int> cuts)
        {
            var result = new List<VolumeSegment>();
            if (points.Count == 0 || first < 0 || last >= points.Count || first > last)
            {
                return result;
            }

            var warmup = Enumerable.Range(Math.Max(0, first - StatsWindow), first - Math.Max(0, first - StatsWindow))
                .Select(k => TradedValueOf(points[k]))
                .ToList();
            decimal? warmupAverage = warmup.Count > 0 ? warmup.Average() : null;

            var bounds = new List<int> { first };
            bounds.AddRange(cuts.OrderBy(c => c));
            bounds.Add(last + 1);

            for (int k = 0; k < bounds.Count - 1; k++)
            {
                int a = bounds[k], b = bounds[k + 1] - 1;
                var segment = new VolumeSegment { Number = k + 1, From = points[a].Date, To = points[b].Date, Candles = b - a + 1 };

                var startPrice = a > 0 ? points[a - 1].Close : points[a].Open;
                segment.ChangePct = startPrice != 0 ? (points[b].Close / startPrice - 1m) * 100m : null;

                decimal total = 0;
                for (int i = a; i <= b; i++)
                {
                    var value = TradedValueOf(points[i]);
                    total += value;
                    switch (CandleKind(points[i].Open, points[i].Close))
                    {
                        case "up": segment.UpValue += value; break;
                        case "down": segment.DownValue += value; break;
                        default: segment.FlatValue += value; break;
                    }
                }

                var directional = segment.UpValue + segment.DownValue;
                segment.UpSharePct = directional != 0 ? segment.UpValue / directional * 100m : null;
                segment.DownSharePct = directional != 0 ? segment.DownValue / directional * 100m : null;
                segment.NetValue = segment.UpValue - segment.DownValue;
                segment.AverageValue = total / segment.Candles;
                segment.RelativeVolume = warmupAverage is decimal avg && avg != 0 ? segment.AverageValue / avg : null;
                segment.DominantSide = segment.UpSharePct switch
                {
                    > 50m => "up",
                    < 50m => "down",
                    _ => null
                };
                result.Add(segment);
            }

            // Comparación con el tramo anterior (D21): volumen por vela y volumen del lado que manda
            for (int k = 1; k < result.Count; k++)
            {
                var previous = result[k - 1];
                var current = result[k];
                current.VsPreviousAverage = previous.AverageValue != 0 ? current.AverageValue / previous.AverageValue : null;
                var previousDominant = DominantValue(previous);
                current.VsPreviousDominant = DominantValue(current) is decimal mine && previousDominant is decimal theirs && theirs != 0
                    ? mine / theirs
                    : null;
            }
            return result;
        }

        private static decimal? DominantValue(VolumeSegment s) => s.DominantSide switch
        {
            "up" => s.UpValue,
            "down" => s.DownValue,
            _ => null
        };

        private static string SideName(string? side) => side == "up" ? "verde" : "rojo";

        private static string DirectionName(VolumeSegment s) => s.ChangePct switch
        {
            > 0m => "subida",
            < 0m => "bajada",
            _ => "lateral"
        };

        private static string Times(decimal value) =>
            "x" + Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("es-ES"));

        /// <summary>
        /// Frase que compara el tramo <paramref name="current"/> con el anterior (D21), la misma en el panel y en el README.
        /// Null en el primer tramo o si no hay volumen con que comparar.
        /// </summary>
        public static string? DescribeComparison(VolumeSegment previous, VolumeSegment current)
        {
            if (current.VsPreviousAverage is not decimal perCandle)
            {
                return null;
            }

            string Label(VolumeSegment s) => s.DominantSide == null
                ? DirectionName(s)
                : $"{DirectionName(s)}, manda el {SideName(s.DominantSide)}";

            var text = $"Tramo {current.Number} ({Label(current)}) frente al {previous.Number} ({Label(previous)}): {Times(perCandle)} de volumen por vela";
            if (current.VsPreviousDominant is decimal dominant)
            {
                text += $"; su {SideName(current.DominantSide)} es {Times(dominant)} el {SideName(previous.DominantSide)} del tramo {previous.Number}";
            }
            return text + ".";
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
