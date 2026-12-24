namespace FINANCEAPP.Services
{
    /// <summary>
    /// Módulos de la aplicación que se pueden activar o desactivar desde Configuración (SPEC-20-02).
    /// Inicio, Dashboard y Configuración no son módulos: están siempre activos.
    /// </summary>
    public enum AppModule
    {
        Companies,
        Funds,
        SafeHaven,
        Properties,
        Bank,
        History,
        Budgets,
        MonetaryPolicy,

        /// <summary>Capturas de datos de cotización de la sección Análisis (SPEC-25-01)</summary>
        Datasets,

        /// <summary>Noticias financieras de la sección Análisis (SPEC-26-01)</summary>
        News,

        /// <summary>Patrones del gráfico y señales simuladas de la sección Análisis (SPEC-25-02)</summary>
        Patterns
    }

    /// <summary>Nombre y descripción de un módulo para pintar en pantalla</summary>
    public class ModuleInfo
    {
        public AppModule Module { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public bool Enabled { get; set; } = true;
    }

    /// <summary>
    /// Servicio de módulos activables (SPEC-20-02). Desactivar un módulo no borra datos:
    /// solo oculta su pantalla y lo excluye de totales, capturas y movimientos automáticos.
    /// </summary>
    public interface IModuleService
    {
        /// <summary>Se lanza cuando se activa o desactiva un módulo</summary>
        event Action? ModulesChanged;

        /// <summary>Carga el estado de los módulos en la caché (una sola vez)</summary>
        Task EnsureLoadedAsync();

        /// <summary>Indica si el módulo está activo (por defecto sí)</summary>
        Task<bool> IsEnabledAsync(AppModule module);

        /// <summary>Como <see cref="IsEnabledAsync"/>, pero solo desde la caché: llamar antes a <see cref="EnsureLoadedAsync"/></summary>
        bool IsEnabled(AppModule module);

        /// <summary>Si el módulo existe en esta plataforma (en Android, «Capturas de datos» no; SPEC-27-01, RF-7)</summary>
        bool IsAvailable(AppModule module);

        /// <summary>Estado y descripción de todos los módulos</summary>
        Task<List<ModuleInfo>> GetAllAsync();

        /// <summary>Activa o desactiva un módulo y avisa del cambio</summary>
        Task<AppSettingResult> SetEnabledAsync(AppModule module, bool enabled);

        /// <summary>Módulo al que pertenece una ruta (por ejemplo «/fondos/nuevo») o null si es de uso general</summary>
        AppModule? GetModuleForPath(string path);

        /// <summary>Nombre en español del módulo</summary>
        string GetName(AppModule module);
    }
}
