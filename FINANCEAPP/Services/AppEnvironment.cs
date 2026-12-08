using System.Runtime.InteropServices;
using Microsoft.Maui.Storage;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Entorno de la aplicación (SPEC-19-02). En Windows, la versión Release (la que publica /publish-app) es
    /// <b>Producción</b> y la Debug (Visual Studio) es <b>Desarrollo</b>. En el resto de plataformas no cambia nada.
    /// Es el único sitio que decide dónde se guardan la base de datos y los ficheros de cada entorno.
    /// </summary>
    public static class AppEnvironment
    {
        // Propiedad (no constante) para que el compilador no avise de código inalcanzable según la configuración
        public static bool IsProduction { get; } =
#if WINDOWS && !DEBUG
            true;
#else
            false;
#endif

        /// <summary>Nombre para mostrar: «Producción» o «Desarrollo»</summary>
        public static string Name => IsProduction ? "Producción" : "Desarrollo";

        /// <summary>Carpeta de Producción: Documents\FINANCEAPP-Produccion (fuera del repositorio)</summary>
        public static string RootFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FINANCEAPP-Produccion");

        /// <summary>Base de datos de Desarrollo, la de siempre; también es el origen de la copia inicial de Producción</summary>
        public static string DevDatabasePath => Path.Combine(FileSystem.AppDataDirectory, "financeapp.db");

        /// <summary>Base de datos del entorno actual</summary>
        public static string DatabasePath => IsProduction ? Path.Combine(RootFolder, "Data", "financeapp.db") : DevDatabasePath;

        /// <summary>Carpeta por defecto del JSON para la IA (SPEC-17-03)</summary>
        public static string AiFolder => IsProduction
            ? Path.Combine(RootFolder, "IA")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FINANCEAPP", "IA");

        /// <summary>Carpeta por defecto de la sección Análisis: capturas de datos de cotización (SPEC-25-01)</summary>
        public static string AnalysisFolder => IsProduction
            ? Path.Combine(RootFolder, "Analisis")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FINANCEAPP", "Analisis");

        /// <summary>Carpeta por defecto de los Excel exportados (SPEC-20-04)</summary>
        // Descargas en los dos entornos, como pide SPEC-20-04 (SPEC-19-02 la mandó a Producción\Excel entre el 09 y el 15/11/2026)
        public static string ExcelFolder => ExcelSettings.DownloadsFolder;

        /// <summary>Copias de la base de datos previas a importar un Excel o a migrar la identidad de los registros</summary>
        public static string ImportBackupsFolder => IsProduction
            ? Path.Combine(RootFolder, "Backups", "import")
            : Path.Combine(FileSystem.AppDataDirectory, "import-backups");

        /// <summary>Ficheros temporales (Excel compartido y documentos de inmuebles abiertos)</summary>
        public static string CacheFolder => IsProduction ? Path.Combine(RootFolder, "Cache") : FileSystem.CacheDirectory;

        /// <summary>
        /// Aviso de un solo uso que enseña el diseño al arrancar: Producción preparada con una copia de los datos o una
        /// copia de seguridad diaria que falló. Se vacía al cerrarlo.
        /// </summary>
        public static string? StartupNotice { get; set; }

        /// <summary>
        /// Enseña el motivo en un aviso de Windows y cierra la aplicación sin haber tocado ninguna base de datos
        /// (SPEC-19-02, RF-3 y RF-4)
        /// </summary>
        public static void ShowFatalAndExit(string message)
        {
#if WINDOWS
            MessageBoxW(IntPtr.Zero, message, "FINANCEAPP · Producción", 0x10 /* MB_ICONERROR */);
#endif
            Environment.Exit(1);
        }

#if WINDOWS
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
#endif
    }
}
