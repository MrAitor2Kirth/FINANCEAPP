namespace FINANCEAPP.Services
{
    /// <summary>
    /// Importa filas nuevas desde un Excel con la estructura de la lista (SPEC-20-03). Nunca modifica ni borra los datos introducidos.
    /// </summary>
    public interface IListExcelImportService
    {
        /// <summary>Valida el fichero y cuenta filas nuevas, existentes y con error. No escribe nada.</summary>
        Task<ExcelImportPreview> PreviewAsync(ExcelListKind kind, string fileName, byte[] content, string? parentName);

        /// <summary>Hace una copia de la BD y añade las filas nuevas en una sola transacción: entran todas o ninguna</summary>
        Task<ExcelImportResult> CommitAsync(ExcelImportPreview preview);

        /// <summary>
        /// Lee un Excel de presupuestos para el formulario de un presupuesto (SPEC-22-02, RF-8): valida como el listado, ignora
        /// Año y Presupuesto, omite las filas que ya están en el formulario y devuelve las líneas nuevas sin guardar. No escribe nada.
        /// </summary>
        /// <param name="formLines">Líneas que tiene ahora el formulario, guardadas o no</param>
        /// <param name="isCurrent">El presupuesto está marcado como vigente en el formulario (aviso de RF-6)</param>
        Task<BudgetLinesImportPreview> PreviewBudgetLinesAsync(string fileName, byte[] content, IReadOnlyList<FINANCEAPP.Models.BudgetLine> formLines, bool isCurrent);
    }

    /// <summary>Vista previa de las líneas que entrarían en el formulario de un presupuesto (SPEC-22-02, RF-8)</summary>
    public class BudgetLinesImportPreview
    {
        public ExcelImportPreview Preview { get; init; } = new();

        /// <summary>Líneas nuevas, sin Id ni presupuesto: se guardan con el formulario</summary>
        public List<FINANCEAPP.Models.BudgetLine> NewLines { get; init; } = new();
    }
}
