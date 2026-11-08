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
    }
}
