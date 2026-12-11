namespace FINANCEAPP.Services
{
    /// <summary>Una historia que se envía a la IA: número, titular y medios. Nada más (SPEC-26-01, RF-9)</summary>
    public sealed record NewsAiItem(int Number, string Title, string Publishers);

    /// <summary>Puntuación de la IA de una historia</summary>
    public sealed record NewsAiScore(int Number, int Score, string Summary);

    public class NewsAiResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
        public List<NewsAiScore> Scores { get; set; } = new();
    }

    /// <summary>
    /// Llamada a la API de Claude para puntuar titulares (SPEC-26-01, RF-9). Solo envía titulares y medios. La clave sale
    /// del almacén seguro y nunca se escribe en mensajes ni registros.
    /// </summary>
    public interface INewsAiScorer
    {
        Task<NewsAiResult> ScoreAsync(IReadOnlyList<NewsAiItem> items, CancellationToken cancellationToken = default);
    }
}
