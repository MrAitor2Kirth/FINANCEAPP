namespace FINANCEAPP.Services
{
    /// <summary>
    /// Guarda la clave de API de FRED (Reserva Federal de St. Louis) solo en el almacén seguro del sistema (SPEC-24-01,
    /// RF-2). Nunca va a la base de datos, a las copias de seguridad, a los registros ni a un mensaje de error.
    /// </summary>
    public interface IFredApiKeyStore
    {
        /// <summary>Indica si hay una clave guardada</summary>
        Task<bool> HasKeyAsync();

        /// <summary>Devuelve la clave guardada o null. Solo para enviarla a FRED</summary>
        Task<string?> GetKeyAsync();

        /// <summary>Clave enmascarada para mostrar (•••• y los 4 últimos caracteres), o null</summary>
        Task<string?> GetMaskedKeyAsync();

        /// <summary>Guarda la clave. Rechaza vacíos</summary>
        Task<AppSettingResult> SaveKeyAsync(string key);

        /// <summary>Elimina la clave guardada</summary>
        Task<AppSettingResult> RemoveKeyAsync();
    }
}
