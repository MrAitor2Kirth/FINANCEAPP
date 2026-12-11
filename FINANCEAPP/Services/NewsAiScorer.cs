using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Puntuación de titulares con la API de mensajes de Anthropic (SPEC-26-01, RF-9), como ClaudeDocumentReader.
    /// Solo se llama tras la confirmación del usuario en /news.
    /// </summary>
    public class NewsAiScorer : INewsAiScorer
    {
        private const string ApiUrl = "https://api.anthropic.com/v1/messages";
        private const int MaxSummaryLength = 300;

        private const string Prompt =
            "Eres un analista de mercados que ayuda a un inversor particular español. Para cada noticia de la lista (titular y medios), " +
            "puntúa de 0 a 10 su relevancia para los mercados financieros y para un inversor, y resúmela en una sola línea en español " +
            "(máximo 140 caracteres), sin inventar datos que no estén en el titular. Responde SOLO con un JSON, sin texto adicional, " +
            "con esta forma exacta: [{\"n\": número de la noticia, \"score\": entero de 0 a 10, \"summary\": \"resumen\"}].\n\nNoticias:\n";

        private readonly HttpClient _httpClient;
        private readonly IClaudeApiKeyStore _keyStore;
        private readonly IAppSettingsService _settings;

        public NewsAiScorer(HttpClient httpClient, IClaudeApiKeyStore keyStore, IAppSettingsService settings)
        {
            _httpClient = httpClient;
            _keyStore = keyStore;
            _settings = settings;
        }

        /// <summary>Texto que se envía (también sirve para estimar los tokens)</summary>
        public static string BuildPrompt(IReadOnlyList<NewsAiItem> items)
        {
            var builder = new StringBuilder(Prompt);
            foreach (var item in items)
            {
                builder.Append(item.Number.ToString(CultureInfo.InvariantCulture)).Append(". ")
                    .Append(item.Title.Replace('\n', ' ')).Append(" · ").Append(item.Publishers).Append('\n');
            }

            return builder.ToString();
        }

        /// <summary>Tokens aproximados de la petición y la respuesta (unos 4 caracteres por token)</summary>
        public static int EstimateTokens(IReadOnlyList<NewsAiItem> items) => BuildPrompt(items).Length / 4 + items.Count * 45;

        public async Task<NewsAiResult> ScoreAsync(IReadOnlyList<NewsAiItem> items, CancellationToken cancellationToken = default)
        {
            if (items.Count == 0)
            {
                return new NewsAiResult { Success = true };
            }

            var key = await _keyStore.GetKeyAsync();
            if (string.IsNullOrEmpty(key))
            {
                return Fail("No hay clave de API de Claude guardada. Añádela en Configuración.");
            }

            var model = await _settings.GetAiModelAsync();
            var body = new
            {
                model,
                max_tokens = Math.Min(8000, 200 + items.Count * 70),
                messages = new[] { new { role = "user", content = BuildPrompt(items) } }
            };

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl) { Content = JsonContent.Create(body) };
                request.Headers.Add("x-api-key", key);
                request.Headers.Add("anthropic-version", "2023-06-01");

                using var response = await _httpClient.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return Fail(MapError(response.StatusCode));
                }

                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                return Parse(json, items.Select(i => i.Number).ToHashSet());
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Fail("Puntuación cancelada.");
            }
            catch (TaskCanceledException)
            {
                return Fail("La IA ha tardado demasiado en responder. Inténtalo de nuevo.");
            }
            catch (HttpRequestException)
            {
                return Fail("Sin conexión con el servicio de IA. Revisa tu conexión a internet.");
            }
            catch (Exception)
            {
                return Fail("No se pudieron puntuar las noticias con IA.");
            }
        }

        private static string MapError(HttpStatusCode status) => (int)status switch
        {
            401 or 403 => "La clave de API de Claude no es válida. Revísala en Configuración.",
            404 or 400 => "La IA rechazó la petición. Revisa el nombre del modelo en Configuración.",
            429 => "Se ha superado el límite de uso de la API. Espera un momento y vuelve a intentarlo.",
            >= 500 => "El servicio de IA no está disponible ahora. Inténtalo más tarde.",
            _ => "No se pudieron puntuar las noticias con IA."
        };

        /// <summary>Lee el JSON de la respuesta. Si no es válido o no trae ninguna puntuación, falla y no se guarda nada.</summary>
        public static NewsAiResult Parse(string responseJson, IReadOnlySet<int> numbers)
        {
            try
            {
                using var doc = JsonDocument.Parse(responseJson);
                var text = string.Concat(doc.RootElement.GetProperty("content").EnumerateArray()
                    .Where(b => b.TryGetProperty("type", out var t) && t.GetString() == "text")
                    .Select(b => b.GetProperty("text").GetString()));

                var match = Regex.Match(text, @"\[.*\]", RegexOptions.Singleline);
                if (!match.Success)
                {
                    return Fail("No se entendió la respuesta de la IA. Se mantiene el orden por reglas.");
                }

                using var parsed = JsonDocument.Parse(match.Value);
                var scores = new List<NewsAiScore>();
                foreach (var element in parsed.RootElement.EnumerateArray())
                {
                    if (!element.TryGetProperty("n", out var n) || !n.TryGetInt32(out var number) || !numbers.Contains(number)
                        || !element.TryGetProperty("score", out var s))
                    {
                        continue;
                    }

                    var score = s.ValueKind == JsonValueKind.Number && s.TryGetDecimal(out var value) ? (int)Math.Round(value) : -1;
                    if (score < 0 || score > 10)
                    {
                        continue;
                    }

                    var summary = element.TryGetProperty("summary", out var sm) && sm.ValueKind == JsonValueKind.String
                        ? (sm.GetString() ?? string.Empty).Trim()
                        : string.Empty;
                    scores.Add(new NewsAiScore(number, score, NewsRules.Truncate(summary, MaxSummaryLength)));
                }

                if (scores.Count == 0)
                {
                    return Fail("La IA no devolvió ninguna puntuación válida. Se mantiene el orden por reglas.");
                }

                return new NewsAiResult { Success = true, Scores = scores.GroupBy(x => x.Number).Select(g => g.First()).ToList() };
            }
            catch (Exception)
            {
                return Fail("No se entendió la respuesta de la IA. Se mantiene el orden por reglas.");
            }
        }

        private static NewsAiResult Fail(string message) => new() { Success = false, ErrorMessage = message };
    }
}
