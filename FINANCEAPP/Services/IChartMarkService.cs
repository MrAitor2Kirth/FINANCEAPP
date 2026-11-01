using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Marcas temporales del gráfico de cotización (SPEC-05-03): de una empresa o globales (todas las empresas).
    /// </summary>
    public interface IChartMarkService
    {
        /// <summary>
        /// Marcas de la empresa y marcas globales, activas e inactivas, de la más reciente a la más antigua.
        /// </summary>
        Task<List<ChartMark>> GetForCompanyAsync(int companyId);

        /// <summary>
        /// Todas las marcas (de empresa y globales) con el nombre de su empresa, de la más reciente a la más antigua
        /// (SPEC-05-05). Sin seguimiento.
        /// </summary>
        Task<List<ChartMarkListItem>> GetAllAsync();

        /// <summary>
        /// Crea una marca desde el gráfico de la empresa indicada (de Empresa o Global según <see cref="ChartMarkInput.IsGlobal"/>).
        /// </summary>
        Task<ChartMarkResult> CreateAsync(int companyId, ChartMarkInput input);

        /// <summary>
        /// Edita fecha, descripción y tipo. Una marca que pasa a ser de Empresa queda ligada a <paramref name="companyId"/>
        /// (la empresa del gráfico desde el que se edita).
        /// </summary>
        Task<ChartMarkResult> UpdateAsync(int markId, int companyId, ChartMarkInput input);

        /// <summary>
        /// Activa o desactiva una marca (una marca inactiva no se dibuja).
        /// </summary>
        Task<ChartMarkResult> SetActiveAsync(int markId, bool isActive);

        /// <summary>
        /// Borra una marca. Una global desaparece del gráfico de todas las empresas.
        /// </summary>
        Task<ChartMarkResult> DeleteAsync(int markId);
    }

    /// <summary>
    /// Datos del formulario de una marca (copia: el formulario no enlaza la entidad del contexto)
    /// </summary>
    /// <summary>
    /// Una marca del listado /marks (SPEC-05-05)
    /// </summary>
    public class ChartMarkListItem
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; }

        /// <summary>Empresa de la marca; null = Global</summary>
        public int? CompanyId { get; set; }

        /// <summary>Nombre de la empresa («Empresa borrada» si ya no existe); null = Global</summary>
        public string? CompanyName { get; set; }

        public bool IsGlobal => CompanyId == null;
    }

    /// <summary>
    /// Filtros del listado de marcas (SPEC-05-05, RF-3): empresa («Todas», «Solo globales» o una empresa) y estado
    /// </summary>
    public static class ChartMarkFilter
    {
        public const string AllCompanies = "all";
        public const string GlobalOnly = "global";
        public const string AllStates = "all";
        public const string ActiveOnly = "active";
        public const string InactiveOnly = "inactive";

        /// <summary>
        /// Aplica los filtros: empresa = AllCompanies, GlobalOnly o el Id de una empresa (solo sus marcas);
        /// estado = AllStates, ActiveOnly o InactiveOnly
        /// </summary>
        public static List<ChartMarkListItem> Apply(IEnumerable<ChartMarkListItem> marks, string companyFilter, string stateFilter)
        {
            var result = marks;
            if (companyFilter == GlobalOnly)
            {
                result = result.Where(m => m.IsGlobal);
            }
            else if (int.TryParse(companyFilter, out var companyId))
            {
                result = result.Where(m => m.CompanyId == companyId);
            }

            result = stateFilter switch
            {
                ActiveOnly => result.Where(m => m.IsActive),
                InactiveOnly => result.Where(m => !m.IsActive),
                _ => result
            };

            return result.ToList();
        }
    }

    public class ChartMarkInput
    {
        /// <summary>Fecha de la marca</summary>
        public DateTime Date { get; set; } = DateTime.Today;

        /// <summary>Descripción</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>true = Global (todas las empresas); false = solo esta empresa</summary>
        public bool IsGlobal { get; set; }
    }

    /// <summary>
    /// Resultado de una operación sobre las marcas
    /// </summary>
    public class ChartMarkResult
    {
        /// <summary>true si se guardó</summary>
        public bool Success { get; set; }

        /// <summary>Mensaje de error en español si no se guardó</summary>
        public string? ErrorMessage { get; set; }

        /// <summary>Marca guardada (en altas y ediciones)</summary>
        public ChartMark? Mark { get; set; }

        public static ChartMarkResult Fail(string message) => new() { Success = false, ErrorMessage = message };

        public static ChartMarkResult Ok(ChartMark? mark = null) => new() { Success = true, Mark = mark };
    }

    /// <summary>
    /// Marca colocada en un periodo de la temporalidad, lista para dibujar (SPEC-05-03)
    /// </summary>
    public class ChartMarkPoint
    {
        /// <summary>Identificador de la marca</summary>
        public int Id { get; set; }

        /// <summary>Fecha del periodo donde se dibuja</summary>
        public DateTime Date { get; set; }

        /// <summary>Fecha original de la marca (para el tooltip)</summary>
        public DateTime MarkDate { get; set; }

        /// <summary>Descripción</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>true si es global (se dibuja hueca)</summary>
        public bool IsGlobal { get; set; }
    }
}
