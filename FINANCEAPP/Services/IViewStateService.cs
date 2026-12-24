namespace FINANCEAPP.Services
{
    /// <summary>
    /// Vista recordada de cada pantalla mientras la app está abierta (SPEC-27-01, RF-21, cambio 24/12/2026): filtros,
    /// periodo y vista elegida. Solo en memoria: al cerrar la app todo vuelve a lo de siempre y la base no se toca.
    /// </summary>
    public interface IViewStateService
    {
        /// <summary>Estado guardado de la pantalla, o null si no hay</summary>
        T? Get<T>(string key) where T : class;

        /// <summary>Guarda el estado de la pantalla (sustituye al anterior)</summary>
        void Set<T>(string key, T state) where T : class;
    }
}
