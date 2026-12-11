namespace FINANCEAPP.Services
{
    /// <summary>
    /// Traducción al español de titulares y resúmenes de noticias (SPEC-26-01, RF-13, cambio del 11/12/2026) con el servicio
    /// gratuito de Google Translate. No toca la base de datos.
    /// </summary>
    public interface INewsTranslator
    {
        /// <summary>Traduce el titular y, si se indica, el resumen. Guarda el resultado en memoria mientras la app está abierta.</summary>
        Task<NewsTranslation> TranslateAsync(string title, string? summary, CancellationToken cancellationToken = default);
    }

    public class NewsTranslation
    {
        public bool Success { get; set; }
        public bool AlreadySpanish { get; set; }
        public string? Title { get; set; }
        public string? Summary { get; set; }
        public string? Error { get; set; }
    }
}
