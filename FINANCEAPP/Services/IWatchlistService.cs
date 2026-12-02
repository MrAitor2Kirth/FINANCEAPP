using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Listas de seguimiento (SPEC-01-13): listas con nombre de símbolos de Yahoo, su precio guardado y su descarga.
    /// No cuentan en el patrimonio.
    /// </summary>
    public interface IWatchlistService
    {
        /// <summary>
        /// Listas en orden con sus valores en orden, con el nombre a mostrar resuelto y la empresa propia de cada valor.
        /// Se leen sin seguimiento: son copias para pintar.
        /// </summary>
        /// <param name="onlyHome">Solo las marcadas «Mostrar en Inicio»</param>
        Task<List<Watchlist>> GetListsAsync(bool onlyHome = false);

        /// <summary>Alta (id nulo) o edición de una lista, con nombre obligatorio y único y el límite de listas</summary>
        Task<WatchlistResult> SaveListAsync(int? id, string name, bool showOnHome);

        /// <summary>Borra la lista y sus valores en una transacción</summary>
        Task<WatchlistResult> DeleteListAsync(int id);

        /// <summary>Sube o baja una lista un puesto</summary>
        Task<WatchlistResult> MoveListAsync(int id, bool up);

        /// <summary>
        /// Alta (Id nulo) o edición de un valor: normaliza el símbolo, comprueba que no se repita en la lista, el límite
        /// de valores y el objetivo. Si el símbolo es nuevo o cambia, borra la cotización guardada
        /// (<see cref="WatchlistResult.SymbolChanged"/>: la página pide entonces la cotización).
        /// </summary>
        Task<WatchlistResult> SaveItemAsync(WatchlistItemInput input);

        /// <summary>Borra un valor</summary>
        Task<WatchlistResult> DeleteItemAsync(int id);

        /// <summary>Sube o baja un valor un puesto dentro de su lista</summary>
        Task<WatchlistResult> MoveItemAsync(int id, bool up);

        /// <summary>
        /// Sugerencias para el símbolo: empresas propias, catálogo de mercado e índices, sin repetir símbolos (máx. 15)
        /// </summary>
        Task<List<WatchlistSymbolSuggestion>> SearchSymbolsAsync(string text);

        /// <summary>
        /// Descarga en secuencia la cotización de los valores indicados (una vez por símbolo) y la guarda en todas sus
        /// filas. Sin <paramref name="force"/> se saltan los símbolos intentados hace menos de 1 minuto. La descarga va
        /// fuera de la BD; cada símbolo se guarda al terminar. Cancelar conserva lo ya guardado.
        /// </summary>
        Task<WatchlistRefreshSummary> RefreshQuotesAsync(IEnumerable<int> itemIds, bool force,
            IProgress<WatchlistRefreshProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Lista de la última pestaña abierta en Inicio (AppSettings «Watchlists.HomeTab»); null si no hay</summary>
        Task<int?> GetHomeTabAsync();

        /// <summary>Guarda la pestaña abierta en Inicio</summary>
        Task SaveHomeTabAsync(int watchlistId);
    }

    /// <summary>Datos del formulario de un valor (copia: no enlaza la entidad del contexto)</summary>
    public class WatchlistItemInput
    {
        public int? Id { get; set; }

        public int WatchlistId { get; set; }

        public string Symbol { get; set; } = string.Empty;

        public string? DisplayName { get; set; }

        public decimal? TargetPrice { get; set; }

        /// <summary>"Encima", "Debajo" o vacío (WatchlistRules)</summary>
        public string? TargetDirection { get; set; }
    }

    /// <summary>Resultado de una operación de las listas de seguimiento</summary>
    public class WatchlistResult
    {
        public bool Success { get; set; }

        public string? ErrorMessage { get; set; }

        /// <summary>Id del registro creado o guardado</summary>
        public int? Id { get; set; }

        /// <summary>Si el símbolo del valor es nuevo o ha cambiado (hay que pedir su cotización)</summary>
        public bool SymbolChanged { get; set; }

        public static WatchlistResult Ok(int? id = null, bool symbolChanged = false) =>
            new() { Success = true, Id = id, SymbolChanged = symbolChanged };

        public static WatchlistResult Fail(string message) => new() { Success = false, ErrorMessage = message };
    }

    /// <summary>Sugerencia del campo símbolo</summary>
    public class WatchlistSymbolSuggestion
    {
        public string Symbol { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        /// <summary>«Empresa», «Catálogo» o «Índice»</summary>
        public string Source { get; set; } = string.Empty;
    }

    /// <summary>Avance de una descarga de cotizaciones</summary>
    public class WatchlistRefreshProgress
    {
        /// <summary>Símbolos terminados</summary>
        public int Done { get; set; }

        /// <summary>Símbolos que se van a descargar</summary>
        public int Total { get; set; }

        /// <summary>Símbolo en curso</summary>
        public string Symbol { get; set; } = string.Empty;
    }

    /// <summary>Resumen de una descarga de cotizaciones</summary>
    public class WatchlistRefreshSummary
    {
        /// <summary>Símbolos que se intentaron</summary>
        public int Attempted { get; set; }

        /// <summary>Símbolos con cotización</summary>
        public int Updated { get; set; }

        /// <summary>Símbolos sin cotización</summary>
        public int Failed { get; set; }

        /// <summary>Si se canceló antes de terminar</summary>
        public bool Cancelled { get; set; }
    }
}
