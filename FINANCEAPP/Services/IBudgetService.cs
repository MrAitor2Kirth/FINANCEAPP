using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>Resultado de guardar o borrar un presupuesto</summary>
    public class BudgetResult
    {
        public bool Success { get; init; }
        public string ErrorMessage { get; init; } = string.Empty;

        public static BudgetResult Ok() => new() { Success = true };
        public static BudgetResult Fail(string message) => new() { ErrorMessage = message };
    }

    /// <summary>Un movimiento pendiente de generar (SPEC-22-01, RF-8)</summary>
    public class BudgetPendingItem
    {
        public int BudgetLineId { get; init; }
        public int SeriesKey { get; init; }
        public DateTime PeriodStart { get; init; }
        public DateTime DueDate { get; init; }
        public int Year { get; init; }
        public string Kind { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public decimal Amount { get; init; }
        public int AccountId { get; init; }
        public string AccountName { get; init; } = string.Empty;
    }

    /// <summary>Lo pendiente de generar y las líneas que se saltan</summary>
    public class BudgetPendingResult
    {
        public List<BudgetPendingItem> Items { get; init; } = new();
        public List<string> Warnings { get; init; } = new();

        /// <summary>Sin Fecha desde en Configuración no se genera nada</summary>
        public bool MissingDateFrom { get; init; }
    }

    /// <summary>Resultado de generar los movimientos pendientes</summary>
    public class BudgetGenerationResult
    {
        public bool Success { get; init; }
        public string ErrorMessage { get; init; } = string.Empty;
        public int Created { get; init; }
        public List<string> Warnings { get; init; } = new();
    }

    /// <summary>
    /// Presupuestos de ingresos y gastos personales y generación de sus movimientos bancarios (SPEC-22-01).
    /// </summary>
    public interface IBudgetService
    {
        /// <summary>Presupuestos con sus líneas, del año más reciente al más antiguo. Son copias sin seguimiento.</summary>
        Task<List<Budget>> GetAllAsync();

        /// <summary>Un presupuesto con sus líneas, como copia sin seguimiento; null si no existe</summary>
        Task<Budget?> GetByIdAsync(int id);

        /// <summary>
        /// Valida y guarda cabecera y líneas en una transacción (Id 0 = alta). Conserva el Id de las líneas
        /// que siguen y, si queda vigente, desmarca el otro presupuesto de ese año.
        /// </summary>
        Task<BudgetResult> SaveAsync(Budget budget);

        /// <summary>Copia sin guardar: mismas líneas, no vigente y con las líneas enlazadas a su original</summary>
        Task<Budget?> BuildCopyAsync(int id);

        /// <summary>Borra cabecera y líneas; los movimientos ya creados y su registro se conservan</summary>
        Task<BudgetResult> DeleteAsync(int id);

        /// <summary>Alta de un presupuesto desde Excel (SPEC-22-02): nace no vigente. No abre transacción: va dentro de la importación.</summary>
        Task AddImportedAsync(Budget budget);

        /// <summary>Alta de una línea desde Excel (SPEC-22-02). No abre transacción: va dentro de la importación.</summary>
        Task AddImportedLineAsync(BudgetLine line);

        /// <summary>Calcula lo pendiente sin escribir nada. Sin ajustes, usa los guardados en Configuración.</summary>
        Task<BudgetPendingResult> GetPendingAsync(BudgetSettings? settings = null);

        /// <summary>Crea los movimientos pendientes en una única transacción</summary>
        Task<BudgetGenerationResult> GenerateAsync();

        /// <summary>Genera solo si Automático está activado (arranque de la app, RF-10)</summary>
        Task GenerateIfAutomaticAsync();
    }
}
