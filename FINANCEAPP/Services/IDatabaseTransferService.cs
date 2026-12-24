namespace FINANCEAPP.Services
{
    /// <summary>
    /// Copia de la base para el móvil (SPEC-27-01): exportar en PC y móvil (RF-2) e importar en
    /// Android (RF-3) y, desde el 13/12/2026, en el PC (RF-16).
    /// La contraseña no se guarda en ningún sitio.
    /// </summary>
    public interface IDatabaseTransferService
    {
        /// <summary>Si se puede importar aquí (Android y Windows, RF-16)</summary>
        bool CanImport { get; }

        /// <summary>Fecha de la copia importada en este móvil, o null si no se ha importado ninguna</summary>
        DateTime? ImportedCopyDate { get; }

        /// <summary>
        /// Crea el fichero cifrado con una copia coherente de la base. En Windows lo deja en la carpeta de los Excel
        /// exportados; en Android abre la ventana de compartir.
        /// </summary>
        Task<DatabaseExportResult> ExportAsync(string password, CancellationToken cancellationToken = default);

        /// <summary>
        /// Comprueba el fichero elegido (que es una copia, la contraseña, que la base está entera) y lo deja descifrado
        /// y listo para <see cref="ImportAsync"/>. No toca la base.
        /// </summary>
        Task<DatabaseImportCheck> InspectAsync(Stream file, string password, CancellationToken cancellationToken = default);

        /// <summary>
        /// Sustituye la base de este equipo por la comprobada, con una copia previa de la actual. Después hay que cerrar la
        /// app y volver a abrirla.
        /// </summary>
        Task<DatabaseImportResult> ImportAsync(DatabaseImportCheck check);

        /// <summary>Borra el fichero descifrado de una comprobación que no se va a importar</summary>
        void Discard(DatabaseImportCheck check);
    }

    /// <summary>Resultado de exportar</summary>
    public class DatabaseExportResult
    {
        public bool Success { get; init; }
        public string? ErrorMessage { get; init; }

        /// <summary>Ruta del fichero creado (en Windows)</summary>
        public string? FilePath { get; init; }

        /// <summary>Se abrió la ventana de compartir (en el móvil)</summary>
        public bool Shared { get; init; }
    }

    /// <summary>Resultado de comprobar un fichero antes de importarlo</summary>
    public class DatabaseImportCheck
    {
        public bool IsValid => ErrorMessage == null && DecryptedPath != null;
        public string? ErrorMessage { get; init; }

        /// <summary>Fecha de la copia, para la confirmación</summary>
        public DateTime CreatedAt { get; init; }

        /// <summary>Aviso si la copia viene de una app más nueva («Actualiza la app del móvil para ver todo»)</summary>
        public string? VersionWarning { get; init; }

        /// <summary>Base descifrada, junto a la base actual, lista para sustituirla</summary>
        public string? DecryptedPath { get; init; }

        /// <summary>Quién hizo la copia («PC» o «Móvil»); vacío en copias anteriores al 13/12/2026</summary>
        public string? Origin { get; init; }

        /// <summary>En una copia del móvil, fecha de la copia del PC de la que parte (RF-16)</summary>
        public DateTime? BasedOnCopyAt { get; init; }
    }

    /// <summary>Resultado de importar</summary>
    public class DatabaseImportResult
    {
        public bool Success { get; init; }
        public string? ErrorMessage { get; init; }

        /// <summary>Copia de la base anterior guardada antes de sustituirla</summary>
        public string? BackupPath { get; init; }
    }
}
