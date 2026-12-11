namespace FINANCEAPP.Services
{
    /// <summary>
    /// Plataforma en la que corre la app (SPEC-27-01). Es la única pregunta de plataforma para lo que cambia en el móvil:
    /// la marca <c>platform-android</c> de la página, la franja de la copia, lo que se oculta y lo que no se hace al
    /// arrancar. En Windows todo sigue igual.
    /// </summary>
    public static class AppPlatform
    {
        /// <summary>La app corre en Android</summary>
        public static bool IsAndroid { get; } = OperatingSystem.IsAndroid();
    }
}
