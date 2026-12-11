using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace FINANCEAPP.Services
{
    /// <summary>Noticia leída de un RSS, antes de guardarla (SPEC-26-01)</summary>
    public sealed class NewsFeedItem
    {
        public string Title { get; set; } = string.Empty;
        public string? Summary { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public string? PublisherUrl { get; set; }
        public DateTime PublishedAt { get; set; }
        public bool DateEstimated { get; set; }
    }

    /// <summary>
    /// Convierte un RSS 2.0 (Fed, BCE, Financial Times, Yahoo, Google News) en noticias: titular sin el medio final,
    /// resumen limpio de HTML y recortado, enlace, medio y fecha en hora del equipo. Sin red ni BD.
    /// </summary>
    public static class NewsFeedReader
    {
        /// <summary>
        /// Lee el RSS. Devuelve null si el contenido no es un RSS (página de consentimiento, bloqueo o error), que cuenta
        /// como canal fallido
        /// </summary>
        public static List<NewsFeedItem>? Parse(string content, string defaultPublisher, DateTime now)
        {
            XDocument document;
            try
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
                using var reader = XmlReader.Create(new StringReader(content), settings);
                document = XDocument.Load(reader);
            }
            catch (XmlException)
            {
                return null;
            }

            var items = document.Descendants().Where(e => e.Name.LocalName == "item").ToList();
            if (document.Root == null || (document.Root.Name.LocalName != "rss" && document.Root.Name.LocalName != "RDF"))
            {
                return null;
            }

            var result = new List<NewsFeedItem>();
            foreach (var item in items)
            {
                var rawTitle = Child(item, "title");
                var link = Child(item, "link")?.Trim();
                if (string.IsNullOrWhiteSpace(rawTitle) || string.IsNullOrWhiteSpace(link)
                    || !Uri.TryCreate(link, UriKind.Absolute, out var linkUri) || (linkUri.Scheme != "http" && linkUri.Scheme != "https"))
                {
                    continue;
                }

                var sourceElement = item.Elements().FirstOrDefault(e => e.Name.LocalName == "source");
                var publisher = System.Net.WebUtility.HtmlDecode(sourceElement?.Value.Trim() ?? string.Empty);
                if (string.IsNullOrWhiteSpace(publisher))
                {
                    publisher = defaultPublisher;
                }

                var title = NewsRules.CleanTitle(System.Net.WebUtility.HtmlDecode(rawTitle), publisher);
                if (title.Length == 0)
                {
                    continue;
                }

                var (date, estimated) = ParseDate(Child(item, "pubDate") ?? Child(item, "date"), now);
                result.Add(new NewsFeedItem
                {
                    Title = title,
                    Summary = NewsRules.CleanSummary(Child(item, "description"), title),
                    Url = link.Length > 2000 ? link[..2000] : link,
                    Publisher = NewsRules.Truncate(publisher, 200),
                    PublisherUrl = sourceElement?.Attribute("url")?.Value,
                    PublishedAt = date,
                    DateEstimated = estimated
                });
            }

            return result;
        }

        private static string? Child(XElement item, string name) =>
            item.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value;

        /// <summary>Fecha del RSS en hora del equipo; sin fecha, o con fecha futura, la de descarga (marcada)</summary>
        public static (DateTime Date, bool Estimated) ParseDate(string? text, DateTime now)
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                var cleaned = text.Trim().Replace(" GMT", " +0000").Replace(" UTC", " +0000").Replace(" EST", " -0500").Replace(" EDT", " -0400");
                if (DateTimeOffset.TryParse(cleaned, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
                {
                    var local = parsed.LocalDateTime;
                    if (local <= now.AddHours(1))
                    {
                        return (local, false);
                    }
                }
            }

            return (now, true);
        }
    }
}
