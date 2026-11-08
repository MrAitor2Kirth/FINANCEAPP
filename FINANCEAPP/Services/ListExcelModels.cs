namespace FINANCEAPP.Services
{
    /// <summary>Listas que se exportan a Excel y, en su caso, se importan (SPEC-20-03)</summary>
    public enum ExcelListKind
    {
        Companies,
        Operations,
        Dividends,
        ChartMarks,
        BenchmarkIndices,
        Countries,
        Funds,
        FundOperations,
        FundValues,
        BankAccounts,
        BankOperations,
        SafeHavenAssets,
        SafeHavenOperations,
        Properties,
        PropertyOperations,
        SalesHistory,
        WealthSnapshots,
        MarketCatalog,
        Budgets
    }

    /// <summary>
    /// Fila del fichero de presupuestos (SPEC-22-02): una línea con su cabecera, o la cabecera sola si no tiene líneas.
    /// </summary>
    public record BudgetExcelRow(FINANCEAPP.Models.Budget Budget, FINANCEAPP.Models.BudgetLine? Line)
    {
        /// <summary>Aplana los presupuestos en filas, en el mismo orden</summary>
        public static List<BudgetExcelRow> FromBudgets(IEnumerable<FINANCEAPP.Models.Budget> budgets) => budgets
            .SelectMany(budget => budget.Lines.Count == 0
                ? new[] { new BudgetExcelRow(budget, null) }
                : budget.Lines.Select(line => new BudgetExcelRow(budget, line)))
            .ToList();
    }

    /// <summary>Datos que no están en la fila y solo conoce la página o el servicio de exportación</summary>
    public class ExcelExportContext
    {
        /// <summary>Filas que se exportan</summary>
        public IReadOnlyList<object> Rows { get; init; } = Array.Empty<object>();

        /// <summary>Datos adicionales por Id de la fila</summary>
        public IReadOnlyDictionary<int, object?> Extra { get; init; } = new Dictionary<int, object?>();

        /// <summary>Ticker de cada empresa por Id</summary>
        public IReadOnlyDictionary<int, string> Tickers { get; init; } = new Dictionary<int, string>();
    }

    /// <summary>
    /// Datos de una fila de /companies que dependen de la vista: la empresa real y las cifras que se ven.
    /// </summary>
    public record CompanyExcelExtra(FINANCEAPP.Models.CompanyDetail Real, decimal? WeightPercent, decimal PriceReturn, decimal DividendReturn);

    /// <summary>Resultado de una exportación</summary>
    public class ExcelExportResult
    {
        public bool Success { get; init; }

        public string? ErrorMessage { get; init; }

        /// <summary>Ruta del fichero guardado; en Android, vacía porque se comparte</summary>
        public string? FilePath { get; init; }

        public int RowCount { get; init; }

        public static ExcelExportResult Fail(string message) => new() { Success = false, ErrorMessage = message };
    }

    /// <summary>Error de una fila de la importación</summary>
    public record ExcelImportRowError(int RowNumber, string Column, string Message);

    /// <summary>Resultado de validar un fichero sin escribir nada</summary>
    public class ExcelImportPreview
    {
        public ExcelListKind Kind { get; init; }

        public string? ParentName { get; init; }

        public string FileName { get; init; } = string.Empty;

        /// <summary>Fichero original: se vuelve a validar al confirmar</summary>
        public byte[] Content { get; init; } = Array.Empty<byte>();

        /// <summary>Error que invalida el fichero entero</summary>
        public string? FatalError { get; init; }

        public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

        public IReadOnlyList<ExcelImportRowError> Errors { get; init; } = Array.Empty<ExcelImportRowError>();

        public int NewRows { get; init; }

        public int ExistingRows { get; init; }

        public bool CanCommit => FatalError == null && Errors.Count == 0 && NewRows > 0;
    }

    /// <summary>Resultado de confirmar una importación</summary>
    public class ExcelImportResult
    {
        public bool Success { get; init; }

        public string? ErrorMessage { get; init; }

        public int AddedRows { get; init; }

        /// <summary>Nombre de la copia de la BD hecha antes de importar</summary>
        public string? BackupFileName { get; init; }

        public static ExcelImportResult Fail(string message) => new() { Success = false, ErrorMessage = message };
    }
}
