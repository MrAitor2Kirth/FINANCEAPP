using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Literales y validación de los presupuestos (SPEC-22-01). Clase estática sin acceso a datos.
    /// </summary>
    public static class BudgetRules
    {
        public const string KindIncome = "Ingreso";
        public const string KindExpense = "Gasto";

        public const string PeriodicityWeekly = "Semanal";
        public const string PeriodicityMonthly = "Mensual";
        public const string PeriodicityAnnual = "Anual";

        public const string TimingMonthStart = "Principio de mes";
        public const string TimingMonthEnd = "Final de mes";
        public const string TimingSpecificDay = "Fecha concreta";

        public const int MinYear = 2000;
        public const int MaxYear = 2100;

        public static readonly string[] Kinds = { KindIncome, KindExpense };
        public static readonly string[] Periodicities = { PeriodicityWeekly, PeriodicityMonthly, PeriodicityAnnual };
        public static readonly string[] Timings = { TimingMonthStart, TimingMonthEnd, TimingSpecificDay };
        public static readonly string[] Statuses = { "Básico", "Otros", "Prescindible", "Imprescindible" };
        public static readonly string[] CostTypes = { "Fijo", "Variable" };
        public static readonly string[] Categories = { "Salud", "Vivienda", "Ocio", "Deporte", "Nómina", "Rentas", "Otros" };

        private static readonly string[] MonthNames =
        {
            "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
            "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"
        };

        /// <summary>Nombre del mes en español (1–12)</summary>
        public static string MonthName(int month) => month is >= 1 and <= 12 ? MonthNames[month - 1] : month.ToString();

        /// <summary>Texto de la fecha de generación de una línea para los listados</summary>
        public static string DescribeTiming(BudgetLine line)
        {
            if (line.Periodicity == PeriodicityWeekly)
            {
                return "Cada lunes";
            }

            var timing = line.GenerationTiming == TimingSpecificDay && line.Day.HasValue
                ? $"Día {line.Day.Value}"
                : line.GenerationTiming ?? string.Empty;
            return line.Periodicity == PeriodicityAnnual && line.Month.HasValue
                ? $"{timing} · {MonthName(line.Month.Value)}"
                : timing;
        }

        /// <summary>Limpia los campos que no aplican según la periodicidad y quita los espacios sobrantes</summary>
        public static void Normalize(BudgetLine line)
        {
            line.Description = (line.Description ?? string.Empty).Trim();
            line.Notes = string.IsNullOrWhiteSpace(line.Notes) ? null : line.Notes.Trim();
            // El nombre de la cuenta no se recorta: algunas guardan espacios al final
            line.BankAccountName = string.IsNullOrWhiteSpace(line.BankAccountName) ? null : line.BankAccountName;
            line.DateFrom = line.DateFrom?.Date;
            line.DateTo = line.DateTo?.Date;

            if (line.Periodicity == PeriodicityWeekly)
            {
                line.GenerationTiming = null;
                line.Day = null;
                line.Month = null;
                return;
            }

            if (line.Periodicity != PeriodicityAnnual)
            {
                line.Month = null;
            }

            if (line.GenerationTiming != TimingSpecificDay)
            {
                line.Day = null;
            }
        }

        /// <summary>Mensaje de error en español de la cabecera, o null si es válida</summary>
        public static string? ValidateBudget(Budget budget)
        {
            if (string.IsNullOrWhiteSpace(budget.Description))
            {
                return "La descripción del presupuesto es obligatoria.";
            }

            if (budget.Description.Trim().Length > 200)
            {
                return "La descripción no puede exceder 200 caracteres.";
            }

            return budget.Year is < MinYear or > MaxYear ? $"El año debe estar entre {MinYear} y {MaxYear}." : null;
        }

        /// <summary>Mensaje de error en español de una línea ya normalizada, o null si es válida</summary>
        public static string? ValidateLine(BudgetLine line)
        {
            if (string.IsNullOrWhiteSpace(line.Description))
            {
                return "La descripción de la línea es obligatoria.";
            }

            if (line.Description.Length > 200)
            {
                return "La descripción no puede exceder 200 caracteres.";
            }

            if (!Kinds.Contains(line.Kind))
            {
                return "Elige si la línea es un ingreso o un gasto.";
            }

            if (line.Amount <= 0 || line.Amount > OperationAmountCalculator.MaxAmount)
            {
                return "El precio debe ser mayor que 0 y no superar 999.999.999,99.";
            }

            if (decimal.Round(line.Amount, 2) != line.Amount)
            {
                return "El precio no puede tener más de 2 decimales.";
            }

            if (!Periodicities.Contains(line.Periodicity))
            {
                return "Elige una periodicidad válida.";
            }

            if (line.Periodicity != PeriodicityWeekly)
            {
                if (line.GenerationTiming == null || !Timings.Contains(line.GenerationTiming))
                {
                    return "Elige cuándo se genera: principio de mes, final de mes o fecha concreta.";
                }

                if (line.GenerationTiming == TimingSpecificDay && line.Day is not (>= 1 and <= 31))
                {
                    return "Indica un día entre 1 y 31.";
                }

                if (line.Periodicity == PeriodicityAnnual && line.Month is not (>= 1 and <= 12))
                {
                    return "Elige el mes de la línea anual.";
                }
            }

            if (line.DateFrom.HasValue && line.DateTo.HasValue && line.DateFrom.Value > line.DateTo.Value)
            {
                return "La fecha Desde no puede ser posterior a la fecha Hasta.";
            }

            if (!Statuses.Contains(line.Status))
            {
                return "Elige un estatus válido.";
            }

            if (!CostTypes.Contains(line.CostType))
            {
                return "Elige si es fijo o variable.";
            }

            if (!Categories.Contains(line.Category))
            {
                return "Elige una categoría válida.";
            }

            return line.Notes is { Length: > 500 } ? "Las notas no pueden exceder 500 caracteres." : null;
        }

        /// <summary>Mensaje de error en español de la configuración (RF-6), o null si es válida</summary>
        public static string? ValidateSettings(BudgetSettings settings)
        {
            if (settings.DateFrom.HasValue && settings.DateTo.HasValue && settings.DateFrom.Value.Date > settings.DateTo.Value.Date)
            {
                return "La fecha desde no puede ser posterior a la fecha hasta.";
            }

            if (settings.Automatic && !settings.DateFrom.HasValue)
            {
                return "Para activar Automático indica la fecha desde.";
            }

            return settings.Automatic && !settings.DefaultAccountId.HasValue
                ? "Para activar Automático elige la cuenta por defecto."
                : null;
        }

        /// <summary>Indica si el rango Desde–Hasta de la línea no toca el año del presupuesto (aviso de RF-4)</summary>
        public static bool IsRangeOutsideYear(BudgetLine line, int year) =>
            (line.DateFrom.HasValue && line.DateFrom.Value.Year > year)
            || (line.DateTo.HasValue && line.DateTo.Value.Year < year);

        /// <summary>Copia los valores editables de una línea en otra, sin tocar Id, presupuesto ni origen</summary>
        public static void CopyValues(BudgetLine from, BudgetLine to)
        {
            to.Kind = from.Kind;
            to.Description = from.Description;
            to.Amount = from.Amount;
            to.Periodicity = from.Periodicity;
            to.GenerateMovements = from.GenerateMovements;
            to.GenerationTiming = from.GenerationTiming;
            to.Day = from.Day;
            to.Month = from.Month;
            to.DateFrom = from.DateFrom;
            to.DateTo = from.DateTo;
            to.BankAccountId = from.BankAccountId;
            to.BankAccountName = from.BankAccountName;
            to.Status = from.Status;
            to.CostType = from.CostType;
            to.Category = from.Category;
            to.Notes = from.Notes;
        }
    }

    /// <summary>
    /// Fechas de vencimiento y periodos de una línea (SPEC-22-01, RF-7). Solo cálculo.
    /// </summary>
    public static class BudgetSchedule
    {
        /// <summary>Vencimientos de la línea dentro del año del presupuesto, en orden</summary>
        public static List<DateTime> GetDueDates(BudgetLine line, int year)
        {
            var dates = new List<DateTime>();
            switch (line.Periodicity)
            {
                case BudgetRules.PeriodicityWeekly:
                    var date = new DateTime(year, 1, 1);
                    while (date.DayOfWeek != DayOfWeek.Monday)
                    {
                        date = date.AddDays(1);
                    }

                    for (; date.Year == year; date = date.AddDays(7))
                    {
                        dates.Add(date);
                    }
                    break;

                case BudgetRules.PeriodicityMonthly:
                    for (var month = 1; month <= 12; month++)
                    {
                        dates.Add(ResolveDay(line, year, month));
                    }
                    break;

                case BudgetRules.PeriodicityAnnual:
                    if (line.Month is >= 1 and <= 12)
                    {
                        dates.Add(ResolveDay(line, year, line.Month.Value));
                    }
                    break;
            }

            return dates;
        }

        /// <summary>Inicio del periodo de un vencimiento: día 1 del mes, 1 de enero o el propio lunes</summary>
        public static DateTime GetPeriodStart(BudgetLine line, DateTime dueDate) => line.Periodicity switch
        {
            BudgetRules.PeriodicityAnnual => new DateTime(dueDate.Year, 1, 1),
            BudgetRules.PeriodicityWeekly => dueDate.Date,
            _ => new DateTime(dueDate.Year, dueDate.Month, 1)
        };

        /// <summary>Primer día posterior al periodo que empieza en <paramref name="periodStart"/></summary>
        public static DateTime GetPeriodEnd(BudgetLine line, DateTime periodStart) => line.Periodicity switch
        {
            BudgetRules.PeriodicityAnnual => periodStart.AddYears(1),
            BudgetRules.PeriodicityWeekly => periodStart.AddDays(7),
            _ => periodStart.AddMonths(1)
        };

        private static DateTime ResolveDay(BudgetLine line, int year, int month)
        {
            var lastDay = DateTime.DaysInMonth(year, month);
            var day = line.GenerationTiming switch
            {
                BudgetRules.TimingMonthEnd => lastDay,
                BudgetRules.TimingSpecificDay => Math.Min(line.Day ?? 1, lastDay),
                _ => 1
            };
            return new DateTime(year, month, day);
        }
    }

    /// <summary>Gastos de una categoría en equivalente mensual y anual</summary>
    public class BudgetCategoryTotal
    {
        public string Category { get; init; } = string.Empty;
        public decimal Monthly { get; init; }
        public decimal Annual { get; init; }
    }

    /// <summary>Resumen de un presupuesto (RF-5). Se calcula al leer.</summary>
    public class BudgetTotals
    {
        public decimal MonthlyIncome { get; init; }
        public decimal MonthlyExpense { get; init; }
        public decimal MonthlyBalance => MonthlyIncome - MonthlyExpense;
        public decimal AnnualIncome => MonthlyIncome * 12;
        public decimal AnnualExpense => MonthlyExpense * 12;
        public decimal AnnualBalance => AnnualIncome - AnnualExpense;
        public List<BudgetCategoryTotal> ExpensesByCategory { get; init; } = new();
    }

    /// <summary>
    /// Fórmulas del resumen (SPEC-22-01, RF-5). Solo cálculo.
    /// </summary>
    public static class BudgetSummary
    {
        /// <summary>Mensual = precio; Anual = precio ÷ 12; Semanal = precio × 52 ÷ 12</summary>
        public static decimal MonthlyEquivalent(BudgetLine line) => line.Periodicity switch
        {
            BudgetRules.PeriodicityAnnual => line.Amount / 12m,
            BudgetRules.PeriodicityWeekly => line.Amount * 52m / 12m,
            _ => line.Amount
        };

        public static BudgetTotals Calculate(IEnumerable<BudgetLine> lines)
        {
            var list = lines.ToList();
            var expenses = list.Where(l => l.Kind == BudgetRules.KindExpense).ToList();
            return new BudgetTotals
            {
                MonthlyIncome = list.Where(l => l.Kind == BudgetRules.KindIncome).Sum(MonthlyEquivalent),
                MonthlyExpense = expenses.Sum(MonthlyEquivalent),
                ExpensesByCategory = expenses
                    .GroupBy(l => l.Category)
                    .Select(g =>
                    {
                        var monthly = g.Sum(MonthlyEquivalent);
                        return new BudgetCategoryTotal { Category = g.Key, Monthly = monthly, Annual = monthly * 12 };
                    })
                    .OrderByDescending(c => c.Monthly)
                    .ToList()
            };
        }
    }
}
