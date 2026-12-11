namespace FINANCEAPP.Services
{
    /// <summary>Tipo de entidad del catálogo de noticias (SPEC-26-01, RF-2)</summary>
    public enum NewsEntityKind
    {
        AssetManager,
        CentralBank,
        InternationalPress,
        SpanishPress
    }

    /// <summary>
    /// Canal de descarga de una entidad: un RSS. Con EconomicFilter se descartan los titulares sin palabras clave
    /// económicas; con MaxAgeDays, los de fecha más antigua (páginas fijas de las webs de las gestoras).
    /// </summary>
    public sealed record NewsChannel(string Label, string Url, bool EconomicFilter = false, int? MaxAgeDays = null,
        bool RequireEntityInTitle = false);

    /// <summary>
    /// Entidad del catálogo: clave literal, nombre, tipo, peso en la relevancia, nombres para detectarla en un titular
    /// (se comparan respetando mayúsculas), dominios de su web (para reconocerla como medio) y canales.
    /// </summary>
    public sealed record NewsEntity(string Key, string Name, NewsEntityKind Kind, decimal Weight, string[] Aliases,
        string[] Domains, NewsChannel[] Channels);

    /// <summary>
    /// Catálogo fijo de las 12 entidades de noticias (SPEC-26-01, RF-2). Se cambia aquí, no desde la app.
    /// Canales comprobados el 10/12/2026: RSS propios de la Fed, el BCE y Financial Times; RSS de búsqueda de Google
    /// News para el resto (por sitio, con términos de mercado, y por nombre para lo que la prensa dice de las gestoras).
    /// </summary>
    public static class NewsSourceCatalog
    {
        private const string EnglishEdition = "hl=en-US&gl=US&ceid=US:en";
        private const string SpanishEdition = "hl=es&gl=ES&ceid=ES:es";
        private const string FrenchEdition = "hl=fr&gl=FR&ceid=FR:fr";

        private const string EnglishMarketTerms = "(markets OR stocks OR shares OR \"interest rates\" OR earnings OR bonds OR Fed OR ECB OR inflation)";
        private const string SpanishMarketTerms = "(bolsa OR mercados OR Ibex OR resultados OR tipos OR dividendo OR acciones OR BCE)";

        /// <summary>URL del RSS de búsqueda de Google News para una consulta en una edición</summary>
        public static string GoogleNews(string query, string edition) =>
            $"https://news.google.com/rss/search?q={Uri.EscapeDataString(query)}&{edition}";

        /// <summary>URL del RSS de titulares de Yahoo Finance de un ticker</summary>
        public static string YahooHeadlines(string ticker) =>
            $"https://feeds.finance.yahoo.com/rss/2.0/headline?s={Uri.EscapeDataString(ticker)}&region=US&lang=en-US";

        /// <summary>Edición de Google News según el país del mercado de la empresa</summary>
        public static string EditionFor(string? countryCode) => (countryCode ?? string.Empty).ToUpperInvariant() switch
        {
            "ES" => SpanishEdition,
            "FR" => FrenchEdition,
            _ => EnglishEdition
        };

        public static readonly IReadOnlyList<NewsEntity> Entities = new List<NewsEntity>
        {
            AssetManager("blackrock", "BlackRock", new[] { "BlackRock", "Blackrock" }, new[] { "blackrock.com" },
                "\"BlackRock\""),
            AssetManager("jpmorgan", "J.P. Morgan", new[] { "J.P. Morgan", "JPMorgan", "JP Morgan", "JPM" }, new[] { "jpmorgan.com", "jpmorganchase.com" },
                "(\"JPMorgan\" OR \"J.P. Morgan\")"),
            AssetManager("goldman", "Goldman Sachs", new[] { "Goldman Sachs", "Goldman" }, new[] { "goldmansachs.com", "gs.com" },
                "\"Goldman Sachs\""),
            AssetManager("morganstanley", "Morgan Stanley", new[] { "Morgan Stanley" }, new[] { "morganstanley.com" },
                "\"Morgan Stanley\""),
            AssetManager("vanguard", "Vanguard", new[] { "Vanguard" }, new[] { "vanguard.com", "investor.vanguard.com" },
                "\"Vanguard\" (fund OR funds OR ETF OR investors OR markets)"),

            new("fed", "Reserva Federal", NewsEntityKind.CentralBank, 3m,
                new[] { "Fed", "Federal Reserve", "Reserva Federal", "FOMC", "Powell" },
                new[] { "federalreserve.gov" },
                new[] { new NewsChannel("Reserva Federal · comunicados", "https://www.federalreserve.gov/feeds/press_all.xml") }),
            new("ecb", "BCE", NewsEntityKind.CentralBank, 3m,
                new[] { "BCE", "ECB", "Banco Central Europeo", "European Central Bank", "Lagarde" },
                new[] { "ecb.europa.eu" },
                new[] { new NewsChannel("BCE · comunicados", "https://www.ecb.europa.eu/rss/press.html") }),

            new("bloomberg", "Bloomberg", NewsEntityKind.InternationalPress, 2m,
                new[] { "Bloomberg" }, new[] { "bloomberg.com" },
                new[] { new NewsChannel("Bloomberg · mercados", GoogleNews($"site:bloomberg.com {EnglishMarketTerms} when:1d", EnglishEdition), EconomicFilter: true) }),
            new("ft", "Financial Times", NewsEntityKind.InternationalPress, 2m,
                new[] { "Financial Times" }, new[] { "ft.com" },
                new[] { new NewsChannel("Financial Times · mercados", "https://www.ft.com/markets?format=rss") }),
            new("reuters", "Reuters", NewsEntityKind.InternationalPress, 2m,
                new[] { "Reuters" }, new[] { "reuters.com" },
                new[] { new NewsChannel("Reuters · mercados", GoogleNews($"site:reuters.com {EnglishMarketTerms} when:1d", EnglishEdition), EconomicFilter: true) }),

            new("expansion", "Expansión", NewsEntityKind.SpanishPress, 1.5m,
                new[] { "Expansión" }, new[] { "expansion.com" },
                new[] { new NewsChannel("Expansión · mercados", GoogleNews($"site:expansion.com {SpanishMarketTerms} when:1d", SpanishEdition), EconomicFilter: true) }),
            new("eleconomista", "El Economista", NewsEntityKind.SpanishPress, 1.5m,
                new[] { "elEconomista", "El Economista" }, new[] { "eleconomista.es" },
                new[] { new NewsChannel("El Economista · mercados", GoogleNews($"site:eleconomista.es {SpanishMarketTerms} when:1d", SpanishEdition), EconomicFilter: true) })
        };

        private static NewsEntity AssetManager(string key, string name, string[] aliases, string[] domains, string pressQuery) =>
            new(key, name, NewsEntityKind.AssetManager, 3m, aliases, domains, new[]
            {
                // Lo que publican en su web (solo fechas de los últimos 7 días: Google devuelve también páginas fijas)
                new NewsChannel($"{name} · publicaciones", GoogleNews($"site:{domains[0]} when:7d", EnglishEdition), MaxAgeDays: 7),
                // Lo que la prensa dice de ellas: solo si la gestora sale en el titular
                new NewsChannel($"{name} · en la prensa", GoogleNews($"{pressQuery} when:1d", EnglishEdition), RequireEntityInTitle: true)
            });

        public static NewsEntity? Find(string? key) =>
            string.IsNullOrEmpty(key) ? null : Entities.FirstOrDefault(e => e.Key == key);

        public static string KindName(NewsEntityKind kind) => kind switch
        {
            NewsEntityKind.AssetManager => "Gestoras y bancos de inversión",
            NewsEntityKind.CentralBank => "Bancos centrales",
            NewsEntityKind.InternationalPress => "Prensa internacional",
            NewsEntityKind.SpanishPress => "Prensa española",
            _ => kind.ToString()
        };

        /// <summary>
        /// Entidad del catálogo que es el medio de una noticia, por la web del medio (Google News la da en «source url»)
        /// o por su nombre; null si el medio no es del catálogo
        /// </summary>
        public static NewsEntity? ResolvePublisher(string? publisherName, string? publisherUrl)
        {
            if (!string.IsNullOrWhiteSpace(publisherUrl) && Uri.TryCreate(publisherUrl, UriKind.Absolute, out var uri))
            {
                var host = uri.Host.ToLowerInvariant();
                var byDomain = Entities.FirstOrDefault(e => e.Domains.Any(d => host == d || host.EndsWith("." + d)));
                if (byDomain != null)
                {
                    return byDomain;
                }
            }

            if (string.IsNullOrWhiteSpace(publisherName))
            {
                return null;
            }

            var name = NewsRules.Fold(publisherName).Trim();
            return Entities.FirstOrDefault(e =>
                NewsRules.Fold(e.Name) == name || e.Aliases.Any(a => a.Length > 4 && NewsRules.Fold(a) == name)
                || e.Domains.Any(d => name == d || name == "www." + d));
        }
    }
}
