using System.Globalization;

namespace FINANCEAPP.Services
{
    /// <summary>Observación de un indicador (fecha y valor en la unidad de la fuente)</summary>
    public readonly record struct MacroValue(DateTime Date, decimal Value);

    /// <summary>Fase del balance de un banco central (SPEC-24-01, RF-5)</summary>
    public enum MacroPhase
    {
        Stable,
        Expansion,
        Contraction
    }

    /// <summary>Umbrales de los avisos y banda de «Estable» (SPEC-24-01, RF-5 y RF-8); se cambian en /settings</summary>
    public class MacroSettings
    {
        /// <summary>Movimiento fuerte del balance: variación a 4 semanas o 1 mes, en %</summary>
        public decimal StrongMovePercent { get; set; } = MacroRules.DefaultStrongMovePercent;

        /// <summary>Nivel de la prima de riesgo que dispara el aviso al cruzarlo, en puntos básicos</summary>
        public decimal SpreadThreshold { get; set; } = MacroRules.DefaultSpreadThreshold;

        /// <summary>Banda de «Estable» de la fase: variación a 13 semanas o 3 meses dentro de ±banda, en %</summary>
        public decimal StableBandPercent { get; set; } = MacroRules.DefaultStableBandPercent;
    }

    /// <summary>Aviso detectado por las reglas, aún sin guardar</summary>
    public sealed record MacroAlertDraft(string Rule, string IndicatorKey, string Zone, DateTime ObservationDate, string Message);

    /// <summary>Último valor, variaciones y fase de un indicador (hub, ficha y línea de Inicio)</summary>
    public class MacroIndicatorSummary
    {
        public MacroIndicator Indicator { get; init; } = null!;
        public bool HasData => LastDate.HasValue;
        public decimal? LastValue { get; set; }
        public DateTime? LastDate { get; set; }

        /// <summary>Variación a 4 semanas o 1 mes: % en balances y M2; puntos en tipos y bonos; pb en la prima</summary>
        public decimal? ShortChange { get; set; }

        /// <summary>Variación a 1 año, con el mismo criterio</summary>
        public decimal? YearChange { get; set; }

        /// <summary>Variación a 13 semanas o 3 meses (solo balances), en %</summary>
        public decimal? PhaseChange { get; set; }

        /// <summary>Fase (solo balances con datos suficientes)</summary>
        public MacroPhase? Phase { get; set; }

        /// <summary>Motivo del último error de descarga (sin la clave), o null</summary>
        public string? Error { get; set; }

        public string ValueText => LastValue.HasValue ? MacroRules.FormatValue(Indicator, LastValue.Value) : "Sin datos";
        public string DateText => LastDate.HasValue ? MacroRules.FormatObservationDate(Indicator, LastDate.Value) : string.Empty;
        public string ShortChangeText => MacroRules.FormatChange(Indicator, ShortChange);
        public string YearChangeText => MacroRules.FormatChange(Indicator, YearChange);
        public string ShortWindowText => MacroRules.ShortWindowLabel(Indicator.Frequency);
        public string PhaseText => Phase.HasValue ? MacroRules.PhaseLabel(Phase.Value) : string.Empty;
    }

    /// <summary>
    /// Reglas puras de la política monetaria (SPEC-24-01): variaciones, fase, prima, formato y avisos. Sin estado ni
    /// acceso a datos; las páginas y el JS solo pintan lo que sale de aquí.
    /// </summary>
    public static class MacroRules
    {
        public const string RulePhase = "Fase";
        public const string RuleMove = "Movimiento";
        public const string RuleRate = "Tipos";
        public const string RuleSpread = "Prima";
        public const string RuleM2 = "M2";

        public const decimal DefaultStrongMovePercent = 2m;
        public const decimal DefaultSpreadThreshold = 150m;
        public const decimal DefaultStableBandPercent = 0.5m;

        /// <summary>En la primera descarga solo se avisa de los datos de los últimos 30 días (casos límite)</summary>
        public const int FirstDownloadAlertDays = 30;

        /// <summary>Tiempo mínimo entre actualizaciones automáticas al abrir Inicio (RF-4)</summary>
        public static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromHours(24);

        private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

        // ------------------------------------------------------------------ Ventanas

        /// <summary>Fecha de referencia de la variación corta: 4 semanas (1 mes en series mensuales)</summary>
        public static DateTime ShortLookback(MacroFrequency frequency, DateTime date) =>
            frequency == MacroFrequency.Monthly ? date.AddMonths(-1) : date.AddDays(-28);

        /// <summary>Fecha de referencia de la fase: 13 semanas (3 meses en series mensuales)</summary>
        public static DateTime PhaseLookback(MacroFrequency frequency, DateTime date) =>
            frequency == MacroFrequency.Monthly ? date.AddMonths(-3) : date.AddDays(-91);

        /// <summary>Fecha de referencia de la variación interanual</summary>
        public static DateTime YearLookback(DateTime date) => date.AddYears(-1);

        /// <summary>Inicio del tramo que se vuelve a pedir en cada actualización (FRED y los demás revisan lo reciente)</summary>
        public static DateTime RevisionStart(MacroFrequency frequency, DateTime lastDate) =>
            frequency == MacroFrequency.Monthly ? lastDate.AddMonths(-3) : lastDate.AddDays(-91);

        public static string ShortWindowLabel(MacroFrequency frequency) =>
            frequency == MacroFrequency.Monthly ? "1 mes" : "4 semanas";

        public static string PhaseWindowLabel(MacroFrequency frequency) =>
            frequency == MacroFrequency.Monthly ? "3 meses" : "13 semanas";

        // ------------------------------------------------------------------ Cálculos

        /// <summary>Valor de la última observación con fecha menor o igual que <paramref name="date"/> (lista ordenada)</summary>
        public static decimal? ValueAtOrBefore(IReadOnlyList<MacroValue> points, DateTime date)
        {
            int low = 0, high = points.Count - 1, found = -1;
            while (low <= high)
            {
                var mid = (low + high) / 2;
                if (points[mid].Date <= date)
                {
                    found = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return found >= 0 ? points[found].Value : null;
        }

        /// <summary>Variación porcentual; null si no hay valor de referencia positivo</summary>
        public static decimal? PercentChange(decimal? from, decimal to) =>
            from is > 0m ? Math.Round((to - from.Value) / from.Value * 100m, 2) : null;

        /// <summary>Variación del indicador entre la referencia y el valor: % en balances y M2, diferencia en el resto</summary>
        public static decimal? Change(MacroIndicator indicator, decimal? from, decimal to)
        {
            if (!from.HasValue)
            {
                return null;
            }

            return indicator.IsLevel ? Math.Round(to - from.Value, 2) : PercentChange(from, to);
        }

        /// <summary>Fase según la variación a 13 semanas o 3 meses y la banda de «Estable»</summary>
        public static MacroPhase? GetPhase(decimal? phaseChange, decimal stableBand)
        {
            if (!phaseChange.HasValue)
            {
                return null;
            }

            if (phaseChange.Value > stableBand)
            {
                return MacroPhase.Expansion;
            }

            return phaseChange.Value < -stableBand ? MacroPhase.Contraction : MacroPhase.Stable;
        }

        public static string PhaseLabel(MacroPhase phase) => phase switch
        {
            MacroPhase.Expansion => "Expansión (QE)",
            MacroPhase.Contraction => "Contracción (QT)",
            _ => "Estable"
        };

        private static string PhaseLower(MacroPhase phase) => phase switch
        {
            MacroPhase.Expansion => "expansión (QE)",
            MacroPhase.Contraction => "contracción (QT)",
            _ => "estable"
        };

        /// <summary>
        /// Prima de riesgo por mes: (España − Alemania) × 100 en puntos básicos, solo en los meses con los dos bonos
        /// </summary>
        public static List<MacroValue> BuildSpread(IReadOnlyList<MacroValue> spain, IReadOnlyList<MacroValue> germany)
        {
            var germanyByMonth = new Dictionary<(int, int), decimal>();
            foreach (var point in germany)
            {
                germanyByMonth[(point.Date.Year, point.Date.Month)] = point.Value;
            }

            var result = new List<MacroValue>();
            foreach (var point in spain.OrderBy(p => p.Date))
            {
                if (germanyByMonth.TryGetValue((point.Date.Year, point.Date.Month), out var bund))
                {
                    result.Add(new MacroValue(new DateTime(point.Date.Year, point.Date.Month, 1),
                        Math.Round((point.Value - bund) * 100m, 2)));
                }
            }

            return result;
        }

        /// <summary>Último valor, variaciones y fase de un indicador con sus puntos ordenados por fecha</summary>
        public static MacroIndicatorSummary Summarize(MacroIndicator indicator, IReadOnlyList<MacroValue> points, MacroSettings settings)
        {
            var summary = new MacroIndicatorSummary { Indicator = indicator };
            if (points.Count == 0)
            {
                return summary;
            }

            var last = points[^1];
            summary.LastValue = last.Value;
            summary.LastDate = last.Date;
            summary.ShortChange = Change(indicator, ValueAtOrBefore(points, ShortLookback(indicator.Frequency, last.Date)), last.Value);
            summary.YearChange = Change(indicator, ValueAtOrBefore(points, YearLookback(last.Date)), last.Value);

            if (indicator.Kind == MacroIndicatorKind.Balance)
            {
                summary.PhaseChange = PercentChange(ValueAtOrBefore(points, PhaseLookback(indicator.Frequency, last.Date)), last.Value);
                summary.Phase = GetPhase(summary.PhaseChange, settings.StableBandPercent);
            }

            return summary;
        }

        // ------------------------------------------------------------------ Avisos (RF-8)

        /// <summary>
        /// Hechos de las observaciones con fecha ≥ <paramref name="from"/> (cada una frente a la anterior). Pueden repetir
        /// hechos ya guardados: el servicio descarta los que ya existen (índice único).
        /// </summary>
        public static List<MacroAlertDraft> Evaluate(MacroIndicator indicator, IReadOnlyList<MacroValue> points, DateTime from, MacroSettings settings)
        {
            var drafts = new List<MacroAlertDraft>();
            for (var i = 1; i < points.Count; i++)
            {
                var current = points[i];
                if (current.Date < from)
                {
                    continue;
                }

                var previous = points[i - 1];
                switch (indicator.Kind)
                {
                    case MacroIndicatorKind.Balance:
                        EvaluateBalance(indicator, points, previous, current, settings, drafts);
                        break;
                    case MacroIndicatorKind.Rate when indicator.RateAlerts:
                        if (current.Value != previous.Value)
                        {
                            var verb = current.Value > previous.Value ? "sube" : "baja";
                            var rateName = indicator.Key == "euro.rate" ? "el tipo de la facilidad de depósito" : "el tipo oficial";
                            drafts.Add(Draft(RuleRate, indicator, current.Date,
                                $"{indicator.Subject} {verb} {rateName} del {FormatPercent(previous.Value)} al {FormatPercent(current.Value)} ({FormatObservationDate(indicator, current.Date)})."));
                        }

                        break;
                    case MacroIndicatorKind.M2:
                        var yoy = PercentChange(ValueAtOrBefore(points, YearLookback(current.Date)), current.Value);
                        var previousYoy = PercentChange(ValueAtOrBefore(points, YearLookback(previous.Date)), previous.Value);
                        if (yoy.HasValue && previousYoy.HasValue && yoy.Value != 0m && previousYoy.Value != 0m
                            && Math.Sign(yoy.Value) != Math.Sign(previousYoy.Value))
                        {
                            var text = yoy.Value > 0m ? "vuelve a crecer" : "pasa a caer";
                            drafts.Add(Draft(RuleM2, indicator, current.Date,
                                $"{indicator.Subject} {text}: {FormatSignedPercent(yoy.Value)} interanual ({FormatObservationDate(indicator, current.Date)})."));
                        }

                        break;
                    case MacroIndicatorKind.Spread:
                        var threshold = settings.SpreadThreshold;
                        var crossedUp = previous.Value <= threshold && current.Value > threshold;
                        var crossedDown = previous.Value > threshold && current.Value <= threshold;
                        if (crossedUp || crossedDown)
                        {
                            var text = crossedUp ? "supera" : "baja de";
                            drafts.Add(Draft(RuleSpread, indicator, current.Date,
                                $"{indicator.Subject} {text} los {FormatBasisPoints(threshold)}: {FormatBasisPoints(current.Value)} ({FormatObservationDate(indicator, current.Date)})."));
                        }

                        break;
                }
            }

            return drafts;
        }

        private static void EvaluateBalance(MacroIndicator indicator, IReadOnlyList<MacroValue> points, MacroValue previous, MacroValue current,
            MacroSettings settings, List<MacroAlertDraft> drafts)
        {
            var date = FormatObservationDate(indicator, current.Date);

            var phaseChange = PercentChange(ValueAtOrBefore(points, PhaseLookback(indicator.Frequency, current.Date)), current.Value);
            var phase = GetPhase(phaseChange, settings.StableBandPercent);
            var previousPhase = GetPhase(
                PercentChange(ValueAtOrBefore(points, PhaseLookback(indicator.Frequency, previous.Date)), previous.Value),
                settings.StableBandPercent);
            if (phase.HasValue && previousPhase.HasValue && phase != previousPhase)
            {
                drafts.Add(Draft(RulePhase, indicator, current.Date,
                    $"{indicator.Subject} pasa a {PhaseLower(phase.Value)}: {FormatSignedPercent(phaseChange!.Value)} en {PhaseWindowLabel(indicator.Frequency)} (dato del {date})."));
            }

            // Movimiento fuerte: solo al entrar en el umbral (o al cambiar de sentido), no en cada dato que siga por encima
            var shortChange = PercentChange(ValueAtOrBefore(points, ShortLookback(indicator.Frequency, current.Date)), current.Value);
            var previousShort = PercentChange(ValueAtOrBefore(points, ShortLookback(indicator.Frequency, previous.Date)), previous.Value);
            var threshold = settings.StrongMovePercent;
            if (shortChange.HasValue && Math.Abs(shortChange.Value) > threshold)
            {
                var wasStrong = previousShort.HasValue && Math.Abs(previousShort.Value) > threshold
                    && Math.Sign(previousShort.Value) == Math.Sign(shortChange.Value);
                if (!wasStrong)
                {
                    var verb = shortChange.Value > 0m ? "sube" : "baja";
                    drafts.Add(Draft(RuleMove, indicator, current.Date,
                        $"{indicator.Subject} {verb} un {Math.Abs(shortChange.Value).ToString("0.0", Es)} % en {ShortWindowLabel(indicator.Frequency)} (dato del {date})."));
                }
            }
        }

        private static MacroAlertDraft Draft(string rule, MacroIndicator indicator, DateTime date, string message) =>
            new(rule, indicator.Key, indicator.Zone, date.Date, message.Length > 300 ? message[..300] : message);

        // ------------------------------------------------------------------ Formato

        /// <summary>Valor en su unidad de pantalla: billones con divisa, % o puntos básicos</summary>
        public static string FormatValue(MacroIndicator indicator, decimal value) => indicator.Kind switch
        {
            MacroIndicatorKind.Balance or MacroIndicatorKind.M2 => $"{(value * indicator.ToTrillions).ToString("N2", Es)} bill. {indicator.Currency}",
            MacroIndicatorKind.Spread => FormatBasisPoints(value),
            _ => FormatPercent(value)
        };

        /// <summary>Valor en la unidad de pantalla sin texto (lo que dibuja el gráfico)</summary>
        public static decimal DisplayValue(MacroIndicator indicator, decimal value) =>
            indicator.Kind is MacroIndicatorKind.Balance or MacroIndicatorKind.M2
                ? Math.Round(value * indicator.ToTrillions, 4)
                : Math.Round(value, 2);

        /// <summary>Sufijo de la unidad de pantalla (eje y tooltip del gráfico)</summary>
        public static string DisplayUnit(MacroIndicator indicator) => indicator.Kind switch
        {
            MacroIndicatorKind.Balance or MacroIndicatorKind.M2 => $"bill. {indicator.Currency}",
            MacroIndicatorKind.Spread => "pb",
            _ => "%"
        };

        /// <summary>Decimales de la unidad de pantalla</summary>
        public static int DisplayDecimals(MacroIndicator indicator) => indicator.Kind == MacroIndicatorKind.Spread ? 0 : 2;

        /// <summary>Variación con signo: «+1,4 %», «−0,25 p.» o «+12 pb»; «—» sin dato</summary>
        public static string FormatChange(MacroIndicator indicator, decimal? change)
        {
            if (!change.HasValue)
            {
                return "—";
            }

            return indicator.Kind switch
            {
                MacroIndicatorKind.Balance or MacroIndicatorKind.M2 => FormatSignedPercent(change.Value),
                MacroIndicatorKind.Spread => Signed(change.Value, "0") + " pb",
                _ => Signed(change.Value, "0.00") + " p."
            };
        }

        public static string FormatPercent(decimal value) => value.ToString("0.00", Es) + " %";

        public static string FormatSignedPercent(decimal value) => Signed(value, "0.0") + " %";

        public static string FormatBasisPoints(decimal value) => Math.Round(value, 0).ToString("0", Es) + " pb";

        private static string Signed(decimal value, string format)
        {
            var decimals = format.Contains('.') ? format.Length - format.IndexOf('.') - 1 : 0;
            var rounded = Math.Round(value, decimals);
            var text = Math.Abs(rounded).ToString(format, Es);
            return rounded > 0m ? "+" + text : rounded < 0m ? "−" + text : text;
        }

        /// <summary>Fecha del dato: «octubre de 2026» en series mensuales, dd/MM/yyyy en el resto</summary>
        public static string FormatObservationDate(MacroIndicator indicator, DateTime date) =>
            indicator.Frequency == MacroFrequency.Monthly
                ? date.ToString("MMMM 'de' yyyy", Es)
                : date.ToString("dd/MM/yyyy", Es);

        /// <summary>Valor en la unidad de la fuente para el tooltip («6.732.044 millones de USD»)</summary>
        public static string FormatSourceValue(MacroIndicator indicator, decimal value) =>
            indicator.Kind is MacroIndicatorKind.Balance or MacroIndicatorKind.M2
                ? $"{value.ToString("N0", Es)} {indicator.SourceUnit}"
                : FormatValue(indicator, value);
    }
}
