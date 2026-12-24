using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Capturas de datos de cotización de la sección Análisis (SPEC-25-01): una carpeta por captura con data.csv,
    /// metadata.json, README.md y, en el recorte del gráfico, chart.png. Solo lee el histórico guardado.
    /// </summary>
    public interface IPriceDatasetService
    {
        /// <summary>Empresas con histórico de cotización guardado, ordenadas por nombre</summary>
        Task<List<DatasetCompanyOption>> GetCompaniesWithHistoryAsync();

        /// <summary>Crea la carpeta de una captura. Nunca sobrescribe; si falla, no deja nada a medias</summary>
        Task<PriceDatasetResult> ExportAsync(PriceDatasetRequest request);

        /// <summary>Capturas guardadas en la carpeta de análisis (leídas de sus metadata.json), las más recientes primero</summary>
        Task<PriceDatasetListResult> ListAsync(string? ticker = null);

        /// <summary>Borra la carpeta de una captura; solo dentro de la carpeta de análisis y con metadata.json</summary>
        Task<AppSettingResult> DeleteAsync(string folder);

        /// <summary>Carpeta de análisis que se usa (la de Ajustes o la del entorno)</summary>
        Task<string> GetRootFolderAsync();
    }

    /// <summary>Origen de una captura</summary>
    public enum DatasetSource
    {
        /// <summary>Exportada por fechas desde /datasets</summary>
        Dates,

        /// <summary>Recortada en el gráfico de cotización</summary>
        Chart
    }

    public class DatasetCompanyOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Ticker { get; set; } = string.Empty;
    }

    public class PriceDatasetRequest
    {
        public int CompanyId { get; set; }
        public ChartGranularity Granularity { get; set; } = ChartGranularity.Daily;
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public DatasetSource Source { get; set; } = DatasetSource.Dates;

        /// <summary>Imagen del tramo (solo en el recorte)</summary>
        public byte[]? ChartPng { get; set; }

        /// <summary>Aviso si la imagen no se pudo componer (se guarda la captura sin ella)</summary>
        public string? ImageWarning { get; set; }

        /// <summary>Barras de Horas en memoria (solo en el recorte; Horas no se guarda en la BD)</summary>
        public IReadOnlyList<PriceHistoryPoint>? InMemoryPoints { get; set; }

        /// <summary>
        /// Cortes del recorte (RF-10): fecha de la primera vela de cada tramo nuevo. Vacío = un solo tramo (también por fechas)
        /// </summary>
        public List<DateTime> Cuts { get; set; } = new();

        /// <summary>«auto» si se guardó el corte que propuso la app, «user» si se cambió; null por fechas</summary>
        public string? CutsSource { get; set; }
    }

    public class PriceDatasetResult
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string Folder { get; set; } = string.Empty;
        public int Rows { get; set; }
        public DateTime? FirstDate { get; set; }
        public DateTime? LastDate { get; set; }
        public List<string> Warnings { get; set; } = new();

        public static PriceDatasetResult Fail(string error) => new() { Success = false, Error = error };
    }

    public class PriceDatasetListResult
    {
        public string RootFolder { get; set; } = string.Empty;
        public List<PriceDatasetInfo> Items { get; set; } = new();

        /// <summary>Aviso si la carpeta no se pudo leer</summary>
        public string? Warning { get; set; }
    }

    /// <summary>Una captura del listado, leída de su metadata.json</summary>
    public class PriceDatasetInfo
    {
        public string Folder { get; set; } = string.Empty;
        public string FolderName { get; set; } = string.Empty;
        public string Ticker { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Granularity { get; set; } = string.Empty;
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Rows { get; set; }
        public DateTime? CreatedAt { get; set; }
        public bool HasImage { get; set; }
    }
}
