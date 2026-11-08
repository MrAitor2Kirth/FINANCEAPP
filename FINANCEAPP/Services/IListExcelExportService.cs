using System.Collections;

namespace FINANCEAPP.Services
{
    /// <summary>Exporta a .xlsx las filas que se ven en una lista (SPEC-20-03). Nunca escribe en la BD.</summary>
    public interface IListExcelExportService
    {
        /// <summary>Genera el fichero y lo guarda en la carpeta de Configuración o en Descargas, o lo comparte en móvil</summary>
        Task<ExcelExportResult> ExportAsync(ExcelListKind kind, IEnumerable rows, IReadOnlyDictionary<int, object?>? extra = null, string? parentName = null);

        /// <summary>Abre con la aplicación del sistema un fichero ya exportado</summary>
        Task OpenAsync(string filePath);
    }
}
