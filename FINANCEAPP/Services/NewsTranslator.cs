using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Traducción con el endpoint gratuito y no oficial de Google Translate (translate.googleapis.com, sin clave). Solo se envía
    /// el texto público de la noticia. La caché es estática: dura mientras la app está abierta.
    /// </summary>
    public class NewsTranslator : INewsTranslator
    {
        private const string Endpoint = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=es&dt=t&q=";
        private const int MaxLength = 1500;

        private static readonly ConcurrentDictionary<string, (string Text, string Language)> Cache = new(StringComparer.Ordinal);

        private readonly HttpClient _httpClient;

        public NewsTranslator(HttpClient httpClient)
        {
            _httpClient = httpClient;
            if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
            {
                _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) FINANCEAPP/1.0");
            }
        }

        public async Task<NewsTranslation> TranslateAsync(string title, string? summary, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return new NewsTranslation { Success = false, Error = "No hay texto que traducir." };
            }

            try
            {
                var translatedTitle = await TranslateTextAsync(title, cancellationToken);
                if (translatedTitle.Language.StartsWith("es", StringComparison.OrdinalIgnoreCase))
                {
                    return new NewsTranslation { Success = true, AlreadySpanish = true };
                }

                string? translatedSummary = null;
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    translatedSummary = (await TranslateTextAsync(summary, cancellationToken)).Text;
                }

                return new NewsTranslation { Success = true, Title = translatedTitle.Text, Summary = translatedSummary };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return new NewsTranslation { Success = false, Error = "No se pudo traducir: Google Translate no responde." };
            }
        }

        private async Task<(string Text, string Language)> TranslateTextAsync(string text, CancellationToken cancellationToken)
        {
            var clean = text.Trim();
            if (clean.Length > MaxLength)
            {
                clean = clean[..MaxLength];
            }

            if (Cache.TryGetValue(clean, out var cached))
            {
                return cached;
            }

            using var response = await _httpClient.GetAsync(Endpoint + Uri.EscapeDataString(clean), cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            // Respuesta: [[["traducción","original",…],…], null, "idioma detectado", …]
            var root = json.RootElement;
            var builder = new StringBuilder();
            foreach (var segment in root[0].EnumerateArray())
            {
                if (segment.ValueKind == JsonValueKind.Array && segment.GetArrayLength() > 0 && segment[0].ValueKind == JsonValueKind.String)
                {
                    builder.Append(segment[0].GetString());
                }
            }

            var language = root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String ? root[2].GetString() ?? string.Empty : string.Empty;
            var result = (builder.ToString().Trim(), language);
            if (result.Item1.Length == 0)
            {
                throw new InvalidOperationException("Respuesta vacía.");
            }

            Cache[clean] = result;
            return result;
        }
    }
}
