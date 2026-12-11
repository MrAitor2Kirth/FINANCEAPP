using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FINANCEAPP.Services
{
    /// <summary>Un factor de la relevancia de una historia, para enseñar el desglose (SPEC-26-01, RF-4)</summary>
    public sealed record NewsScorePart(string Label, decimal Points);

    /// <summary>Nombre propio que se repite en varios medios y no es una empresa conocida (SPEC-26-01, RF-12)</summary>
    public sealed record NewsRepeatedName(string Name, int Publishers, List<string> Titles);

    /// <summary>Datos de una historia para puntuarla (cambio del 10/12/2026)</summary>
    public sealed class NewsScoreInput
    {
        /// <summary>Familia de cada medio distinto → peso</summary>
        public Dictionary<string, decimal> Media { get; init; } = new();
        public bool HasUserCompany { get; init; }

        /// <summary>Alguna de sus empresas pesa más del 10 % de tu cartera</summary>
        public bool IsHeavyWeight { get; init; }

        /// <summary>Gestoras distintas que la publican o aparecen en ella</summary>
        public int AssetManagers { get; init; }
        public bool HasPressRelease { get; init; }
        public bool HasCentralBank { get; init; }
        public bool HasAnalystAction { get; init; }
        public bool HasKeywords { get; init; }
    }

    /// <summary>
    /// Reglas de las noticias (SPEC-26-01): literales, normalización de titulares, parecido entre titulares (Jaccard),
    /// filtro económico, palabras clave y relevancia. Funciones puras, sin acceso a la BD ni a la red.
    /// </summary>
    public static class NewsRules
    {
        // Canales de una noticia (NewsArticle.Channel)
        public const string ChannelSource = "Fuente";
        public const string ChannelCompany = "Empresa";
        public const string ChannelSearch = "Búsqueda";

        /// <summary>Las historias del día que se destacan (RF-5)</summary>
        public const int TopOfDay = 20;

        /// <summary>Historias del bloque de Inicio (RF-10)</summary>
        public const int HomeCount = 5;

        /// <summary>Parecido mínimo de dos titulares para ser la misma historia (índice de Jaccard)</summary>
        public const double SimilarityThreshold = 0.60;

        /// <summary>Distancia máxima entre noticias de una misma historia</summary>
        public static readonly TimeSpan StoryWindow = TimeSpan.FromHours(48);

        /// <summary>Descarga automática al abrir /news si la última es más antigua (RF-3)</summary>
        public static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromHours(2);

        /// <summary>Una vista de empresa no vuelve a descargar sus noticias antes de este tiempo (RF-7)</summary>
        public static readonly TimeSpan CompanyRefreshInterval = TimeSpan.FromHours(1);

        /// <summary>Pausa entre peticiones a Google News, para no provocar bloqueos</summary>
        public static readonly TimeSpan GooglePause = TimeSpan.FromSeconds(1);

        public const int MaxSummaryLength = 500;
        public const int MaxTitleLength = 500;
        public const int MaxSearchResults = 300;

        /// <summary>Peso de un medio que no está en el catálogo</summary>
        public const decimal OtherPublisherWeight = 1m;

        // Puntuación (cambio del 10/12/2026, spec sección 11)
        public const decimal MaxMediaPoints = 5m;
        public const decimal UserCompanyBonus = 3m;
        public const decimal HeavyWeightBonus = 1m;
        public const decimal HeavyWeightPercent = 10m;
        public const decimal FirstAssetManagerBonus = 3m;
        public const decimal ExtraAssetManagerBonus = 1m;
        public const decimal AssetManagerAloneBonus = 1m;
        public const decimal PressReleaseBonus = 2m;
        public const decimal CentralBankBonus = 3m;
        public const decimal AnalystActionBonus = 2m;
        public const decimal KeywordBonus = 1m;

        /// <summary>Empresas del bloque «Fuera de tu cartera» y historias del bloque «Mercado»</summary>
        public const int OutsideCount = 3;
        public const int MarketCount = 10;

        /// <summary>Ruido mínimo de una empresa de fuera de tu cartera (medios distintos + gestoras)</summary>
        public const int OutsideMinimumNoise = 3;

        /// <summary>Días anteriores con los que se calcula el ruido habitual de una empresa</summary>
        public const int UsualNoiseDays = 7;

        /// <summary>Medios distintos a partir de los que un nombre «se repite» y cuántos se enseñan</summary>
        public const int RepeatedNameMinPublishers = 4;
        public const int MaxRepeatedNames = 10;

        // Agencias de notas de prensa: una noticia suya es un comunicado de la propia compañía
        private static readonly string[] PressWires =
        {
            "business wire", "businesswire", "globenewswire", "globe newswire", "pr newswire", "prnewswire", "accesswire",
            "newsfile", "cision", "eqs", "cnmv", "actusnews", "nasdaq omx", "notified", "europa press comunicados",
            "comunicae", "newswire", "press release", "investor relations"
        };

        // Recomendaciones y precios objetivo de analistas (+2, en lugar del +1 de palabras clave)
        private static readonly string[] AnalystPatterns =
        {
            "precio objetivo", "rebaja a ", "rebaja la recomendacion", "eleva a ", "mejora a ", "sube a comprar",
            "recomendacion de", "sobreponderar", "infraponderar", "inicia cobertura", "objectif de cours", "releve a ",
            "abaisse a ", "price target", "upgrade", "downgrade", "overweight", "underweight", "outperform",
            "underperform", "initiates coverage", "raises to buy", "cuts to sell", "to neutral", "to buy from", "to sell from"
        };

        // Familias de medios: ediciones y redistribuidores del mismo grupo cuentan como uno
        private static readonly (string Key, string Family)[] PublisherFamilies =
        {
            ("yahoo", "yahoo"), ("msn", "msn"), ("tradingview", "tradingview"), ("investing.com", "investing"),
            ("marketscreener", "marketscreener"), ("zonebourse", "marketscreener"), ("marketbeat", "marketbeat"),
            ("seeking alpha", "seekingalpha"), ("benzinga", "benzinga"), ("google", "google"), ("zacks", "zacks"),
            ("motley fool", "motleyfool"), ("fool.com", "motleyfool")
        };

        private static readonly HashSet<string> RegionWords = new(StringComparer.Ordinal)
        {
            "canada", "australia", "singapore", "uk", "india", "espana", "mexico", "france", "deutschland", "italia", "us",
            "usa", "nz", "hk", "japan", "asia", "europe", "edition", "en", "es", "news", "noticias", "latam", "brasil"
        };

        // Palabras corrientes de los titulares en inglés (van con mayúscula): nunca son un nombre por sí solas
        private static readonly HashSet<string> CommonTitleWords = new(StringComparer.Ordinal)
        {
            "which", "what", "why", "how", "when", "where", "who", "whose", "this", "that", "these", "those", "here", "there",
            "group", "cap", "inc", "corp", "ltd", "plc", "fund", "funds", "trust", "holdings", "partners", "capital", "global",
            "international", "american", "first", "new", "top", "best", "big", "biggest", "high", "low", "record", "next",
            "jan", "feb", "mar", "apr", "jun", "jul", "aug", "sep", "sept", "oct", "nov", "dec", "says", "said", "sees", "set",
            "sets", "gets", "makes", "takes", "plans", "could", "would", "should", "will", "can", "may", "might", "must",
            "just", "now", "still", "again", "also", "even", "only", "more", "most", "less", "much", "many", "some", "any",
            "all", "every", "each", "other", "another", "after", "before", "over", "under", "into", "onto", "amid", "against",
            "between", "during", "without", "within", "about", "above", "below", "near", "off", "back", "down", "up", "out",
            "inside", "behind", "ahead", "week", "weeks", "day", "days", "today", "tomorrow", "yesterday", "year", "years",
            "month", "months", "time", "times", "report", "reports", "news", "update", "outlook", "review", "preview", "guide",
            "here's", "heres", "it's", "its", "don't", "dont", "doesn't", "doesnt", "can't", "cant", "won't", "wont",
            "watch", "buy", "sell", "hold", "should", "stock", "today's", "investors", "investor", "company", "companies",
            "people", "world", "national", "state", "states", "city", "chief", "head", "president", "minister", "former",
            "says", "deal", "deals", "plan", "move", "moves", "talks", "warns", "warning", "risk", "risks", "rise", "rises",
            "fall", "falls", "gain", "gains", "drop", "drops", "jump", "jumps", "surge", "surges", "slump", "slumps"
        };

        // Nombres propios que no son empresas: fuera de «Nombres que se repiten»
        private static readonly HashSet<string> NotCompanyNames = new(StringComparer.Ordinal)
        {
            "eeuu", "ee uu", "estados unidos", "united states", "us", "usa", "uk", "ue", "eu", "union europea", "europa",
            "europe", "china", "japon", "japan", "alemania", "germany", "francia", "france", "italia", "italy", "espana",
            "spain", "reino unido", "britain", "india", "rusia", "russia", "ucrania", "ukraine", "iran", "israel", "mexico",
            "brasil", "brazil", "canada", "suiza", "switzerland", "asia", "america", "latinoamerica", "oriente medio",
            "middle east", "washington", "nueva york", "new york", "londres", "london", "madrid", "paris", "berlin", "pekin",
            "beijing", "tokio", "tokyo", "hong kong", "wall street", "ibex", "nasdaq", "dow", "dow jones", "s&p", "stoxx",
            "trump", "biden", "powell", "lagarde", "warsh", "putin", "xi", "sanchez", "musk", "ceo", "cfo", "ipo", "etf",
            "ai", "ia", "fed", "ecb", "bce", "lunes", "martes", "miercoles", "jueves", "viernes", "sabado", "domingo",
            "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday", "enero", "febrero", "marzo",
            "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre", "january",
            "february", "march", "april", "june", "july", "august", "september", "october", "november", "december",
            "navidad", "christmas", "gobierno", "government", "congreso", "congress", "senado", "senate", "white house",
            "casa blanca", "hacienda", "tesoro", "treasury", "breaking", "exclusive", "exclusiva", "update", "live", "watch",
            "podcast", "video", "opinion", "analysis", "analisis", "nyse", "asx", "tsx", "otc", "lse", "xetra", "bme",
            "euronext", "neutral", "overweight", "underweight", "outperform", "underperform", "equal-weight", "need", "needs",
            "adding", "added", "wall", "liga", "league", "cup", "copa", "street", "industry", "industries", "sector", "small-mid"
        };

        // Palabras vacías en español e inglés (sin tildes, minúsculas), fuera del parecido entre titulares
        private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
        {
            "los", "las", "del", "con", "por", "para", "una", "uno", "unos", "unas", "que", "como", "mas", "pero", "sus",
            "sobre", "tras", "ante", "entre", "hasta", "desde", "sin", "este", "esta", "estos", "estas", "ese", "esa", "son",
            "fue", "han", "hay", "ser", "muy", "ya", "les", "nos", "segun", "cuando", "donde", "porque", "dice", "afirma",
            "the", "and", "for", "with", "from", "that", "this", "its", "are", "was", "has", "have", "will", "into", "over",
            "after", "about", "says", "said", "amid", "than", "more", "new", "out", "his", "her", "their", "they", "you",
            "not", "but", "how", "why", "what", "who", "all", "can", "could", "would", "may", "des", "les", "une", "est",
            "pour", "dans", "aux", "sur", "par", "plus", "qui"
        };

        // Filtro económico (RF-2): un titular de la prensa general se guarda si contiene alguno (sin tildes, minúsculas)
        private static readonly string[] EconomicTerms =
        {
            "bolsa", "mercado", "ibex", "accion", "bono", "tipos", "interes", "inflacion", "bce", "banco central", "resultado",
            "beneficio", "ventas", "dividendo", "opa", "fusion", "adquisicion", "recompra", "prevision", "deuda", "petroleo",
            "euro", "dolar", "pib", "empleo", "paro", "arancel", "cotiza", "wall street", "inversor", "fondo", "banca", "banco",
            "economia", "economic", "ipc", "bitcoin", "oro", "invers", "cartera", "renta", "ahorro", "precio", "credito",
            "hipoteca", "salario", "impuesto", "presupuesto", "crecimiento", "comercio", "yen", "libra",
            "price", "cpi", "boj", "debt", "loan", "refinanc", "invest", "valuation", "capital", "tax", "budget", "trade",
            "wage", "growth", "deal", "sales", "consumer", "retail", "manufactur", "housing", "mortgage", "crypto", "fiscal",
            "forecast", "estimate", "analyst", "valor", "valores", "cotizacion",
            "stock", "share", "market", "bond", "yield", "rate", "inflation", "earning", "profit", "revenue", "dividend",
            "buyback", "merger", "acquisition", "takeover", "outlook", "guidance", "ipo", "economy", "gdp", "jobs", "payroll",
            "tariff", "oil", "dollar", "treasury", "central bank", "investor", "fund", "etf", "fed", "ecb", "nasdaq", "s&p",
            "dow", "equity", "equities", "credit", "bank", "trading", "trader", "currency", "gold", "commodit", "recession",
            "bourse", "marche", "taux", "inflation", "resultats", "benefice"
        };

        // Ruido que no es noticia (RF-2): fichas de cotización y avisos rutinarios de compraventa de participaciones
        private static readonly string[] NoisePatterns =
        {
            "stock price", "share price", "stock quote", "price today", "quote & history", "quote and history", "cours action",
            "cours de bourse", "cours certificat", "cotation ", "cotizacion de", "cotizacion en tiempo real", "treasury share",
            "investment trust", "voting rights", "share capital and", "transaction in own shares", "form 8.3",
            "holding(s) in company", "login", "log in", "sign in", "iniciar sesion"
        };

        // Palabras clave de mercado (+1 en la relevancia): hechos que suelen mover una cotización
        private static readonly string[] MarketKeywords =
        {
            "resultados", "beneficio", "opa", "fusion", "adquisicion", "dividendo", "recompra", "prevision", "previsiones",
            "tipos de interes", "sube los tipos", "baja los tipos", "rebaja", "recorte", "eleva", "salida a bolsa",
            "earnings", "profit", "takeover", "merger", "acquisition", "dividend", "buyback", "guidance", "outlook",
            "interest rate", "rate cut", "rate hike", "downgrade", "upgrade", "ipo", "profit warning", "forecast"
        };

        // Formas jurídicas que se quitan del nombre de una empresa para buscarla en un titular (RF-6)
        private static readonly HashSet<string> LegalForms = new(StringComparer.OrdinalIgnoreCase)
        {
            "s.a.", "s.a", "sa", "se", "s.e.", "inc", "inc.", "corp", "corp.", "corporation", "plc", "n.v.", "nv", "ag", "ltd",
            "ltd.", "limited", "group", "groupe", "holding", "holdings", "co.", "co", "company", "s.p.a.", "spa", "socimi",
            "sca", "s.c.a.", "société", "anonyme", "européenne", "europeenne", "compañía", "compania"
        };

        // Primeras palabras demasiado genéricas para buscarlas solas
        private static readonly HashSet<string> GenericWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "banco", "grupo", "compagnie", "compañía", "compania", "société", "societe", "general", "international", "the",
            "construcciones", "distribuidora", "industria", "industrias", "laboratorio", "laboratorios", "nueva", "global",
            "american", "united", "first", "national", "royal", "deutsche", "banca", "caja", "red", "red eléctrica"
        };

        /// <summary>Minúsculas y sin tildes</summary>
        public static string Fold(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return RemoveDiacritics(text).ToLowerInvariant();
        }

        /// <summary>Quita tildes y diéresis respetando las mayúsculas</summary>
        public static string RemoveDiacritics(string text)
        {
            var decomposed = text.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(decomposed.Length);
            foreach (var c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>
        /// Quita el « - Medio» final que añade Google News (o cualquier final « - X» que sea el medio de la noticia)
        /// </summary>
        public static string CleanTitle(string? title, string? publisher)
        {
            var text = Regex.Replace(title ?? string.Empty, @"\s+", " ").Trim();
            var cut = text.LastIndexOf(" - ", StringComparison.Ordinal);
            if (cut > 0)
            {
                var tail = Fold(text[(cut + 3)..].Trim());
                var source = Fold(publisher).Trim();
                var isPublisher = source.Length > 0 && tail.Length > 0 && tail.Length <= 60
                    && (tail == source || source.Contains(tail) || tail.Contains(source));
                if (isPublisher)
                {
                    text = text[..cut].Trim();
                }
            }

            return Truncate(text, MaxTitleLength);
        }

        /// <summary>
        /// Palabras significativas de un titular: sin tildes, signos ni palabras vacías, de 3 letras o más, y todas las
        /// cifras (dos notas con la misma plantilla y distintas cifras no son la misma historia)
        /// </summary>
        public static List<string> SignificantWords(string? title)
        {
            var folded = Regex.Replace(Fold(title), @"[^\p{L}\p{N}]+", " ");
            return folded.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => (w.Length >= 3 || w.All(char.IsDigit)) && !StopWords.Contains(w))
                .Distinct()
                .ToList();
        }

        /// <summary>Titular normalizado que se guarda en la historia (palabras significativas separadas por espacios)</summary>
        public static string NormalizeTitle(string? title) => Truncate(string.Join(' ', SignificantWords(title)), MaxTitleLength);

        /// <summary>Índice de Jaccard entre dos titulares normalizados; con menos de 3 palabras, solo 1 si son iguales</summary>
        public static double Similarity(string normalizedA, string normalizedB)
        {
            var a = normalizedA.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            var b = normalizedB.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            if (a.Count == 0 || b.Count == 0)
            {
                return 0;
            }

            if (a.Count < 3 || b.Count < 3)
            {
                return a.SetEquals(b) ? 1 : 0;
            }

            var common = a.Count(b.Contains);
            return (double)common / (a.Count + b.Count - common);
        }

        public static bool IsSameStory(string normalizedA, string normalizedB) =>
            Similarity(normalizedA, normalizedB) >= SimilarityThreshold;

        /// <summary>El texto habla de economía o mercados (filtro de los canales de prensa general, RF-2)</summary>
        public static bool IsEconomic(string? text)
        {
            var folded = " " + Regex.Replace(Fold(text), @"[^\p{L}\p{N}&]+", " ") + " ";
            return EconomicTerms.Any(term => folded.Contains(" " + term));
        }

        /// <summary>
        /// El titular no es una noticia: ficha de cotización, aviso rutinario de participaciones o página sin contenido
        /// (menos de 3 palabras significativas en los canales de búsqueda)
        /// </summary>
        public static bool IsNoise(string? title, bool requireWords)
        {
            var folded = Fold(title);
            if (NoisePatterns.Any(folded.Contains))
            {
                return true;
            }

            return requireWords && SignificantWords(title).Count < 3;
        }

        /// <summary>El texto contiene palabras clave de mercado (+1 en la relevancia)</summary>
        public static bool HasMarketKeywords(string? text)
        {
            var folded = " " + Regex.Replace(Fold(text), @"[^\p{L}\p{N}]+", " ") + " ";
            return MarketKeywords.Any(term => folded.Contains(" " + term));
        }

        /// <summary>
        /// Coincidencia de un término como palabra completa respetando las mayúsculas (sin tildes), tal como se escribe o
        /// todo en mayúsculas. Así «orange» en minúscula no es Orange y «BIC» sí es Bic.
        /// </summary>
        public static bool ContainsTerm(string textWithoutDiacritics, string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return false;
            }

            var plain = RemoveDiacritics(term.Trim());
            foreach (var variant in new[] { plain, plain.ToUpperInvariant() }.Distinct())
            {
                var pattern = $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(variant)}(?![\p{{L}}\p{{N}}])";
                if (Regex.IsMatch(textWithoutDiacritics, pattern))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Términos para detectar una empresa en un titular (RF-6): nombre sin forma jurídica, primera palabra si es
        /// distintiva, la palabra que sigue a una genérica («Banco Santander» → «Santander») y el ticker sin sufijo de
        /// bolsa si tiene 3 letras o más
        /// </summary>
        public static List<string> CompanyTerms(string? name, string? ticker)
        {
            var terms = new List<string>();
            var words = Regex.Replace(name ?? string.Empty, @"[\(\),]", " ")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .ToList();
            while (words.Count > 1 && LegalForms.Contains(words[^1]))
            {
                words.RemoveAt(words.Count - 1);
            }

            words = words.Where(w => !LegalForms.Contains(w) || words.Count == 1).ToList();
            if (words.Count > 0)
            {
                var full = string.Join(' ', words);
                if (full.Length >= 3)
                {
                    terms.Add(full);
                }

                if (words.Count > 1)
                {
                    var first = words[0];
                    if (!GenericWords.Contains(first) && first.Length >= 4 && !StopWords.Contains(Fold(first)))
                    {
                        terms.Add(first);
                    }
                    else if (GenericWords.Contains(first) && words.Count == 2 && words[1].Length >= 4)
                    {
                        terms.Add(words[1]);
                    }
                }
            }

            var baseTicker = (ticker ?? string.Empty).Split('.')[0].Trim();
            if (baseTicker.Length >= 3 && baseTicker.All(char.IsLetterOrDigit) && !baseTicker.All(char.IsDigit))
            {
                terms.Add(baseTicker.ToUpperInvariant());
            }

            return terms.Distinct(StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Peso guardado de una historia: cada medio distinto suma su peso (el de su entidad o 1) y cada entidad asociada
        /// que no sea ya uno de sus medios suma el suyo
        /// </summary>
        public static decimal SourceWeight(IEnumerable<(string Identity, decimal Weight)> publishers, IEnumerable<string> entityKeys) =>
            CountedSources(publishers, entityKeys).Values.Sum();

        /// <summary>Medios y entidades distintos de una historia con el peso con que cuentan</summary>
        public static Dictionary<string, decimal> CountedSources(IEnumerable<(string Identity, decimal Weight)> publishers, IEnumerable<string> entityKeys)
        {
            var counted = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var (identity, weight) in publishers)
            {
                counted.TryAdd(identity, weight);
            }

            foreach (var key in entityKeys)
            {
                var entity = NewsSourceCatalog.Find(key);
                if (entity != null)
                {
                    counted.TryAdd(entity.Key, entity.Weight);
                }
            }

            return counted;
        }

        /// <summary>Identidad de un medio para no contarlo dos veces: su clave del catálogo o su nombre</summary>
        public static string PublisherIdentity(string? sourceKey, string publisher) =>
            !string.IsNullOrEmpty(sourceKey) ? sourceKey : "p:" + Fold(publisher).Trim();

        /// <summary>
        /// Puntuación de una historia al leer (cambio del 10/12/2026): medios distintos por familia (tope 5), empresa tuya,
        /// peso en cartera, gestoras sobre tu empresa (+3 y +1 cada una más) o sin ella (+1), comunicado propio, banco
        /// central y recomendación de analista (+2) o palabras clave (+1), con su desglose
        /// </summary>
        public static (decimal Total, List<NewsScorePart> Parts) Score(NewsScoreInput input)
        {
            var parts = new List<NewsScorePart>();
            var mediaCount = input.Media.Count;
            var media = Math.Min(MaxMediaPoints, input.Media.Values.Sum());
            parts.Add(new NewsScorePart(mediaCount == 1 ? "1 medio" : $"{mediaCount} medios{(input.Media.Values.Sum() > MaxMediaPoints ? " (tope)" : string.Empty)}", media));

            if (input.HasUserCompany)
            {
                parts.Add(new NewsScorePart("Empresa tuya o en seguimiento", UserCompanyBonus));
                if (input.IsHeavyWeight)
                {
                    parts.Add(new NewsScorePart($"Pesa más del {HeavyWeightPercent:0} % de tu cartera", HeavyWeightBonus));
                }
            }

            if (input.AssetManagers > 0)
            {
                if (input.HasUserCompany)
                {
                    var points = FirstAssetManagerBonus + (input.AssetManagers - 1) * ExtraAssetManagerBonus;
                    parts.Add(new NewsScorePart(input.AssetManagers == 1 ? "Gestora sobre tu empresa" : $"{input.AssetManagers} gestoras sobre tu empresa", points));
                }
                else
                {
                    parts.Add(new NewsScorePart("Gestora (sin tus empresas)", AssetManagerAloneBonus));
                }
            }

            if (input.HasPressRelease)
            {
                parts.Add(new NewsScorePart("Comunicado de la compañía", PressReleaseBonus));
            }

            if (input.HasCentralBank)
            {
                parts.Add(new NewsScorePart("Banco central", CentralBankBonus));
            }

            if (input.HasAnalystAction)
            {
                parts.Add(new NewsScorePart("Recomendación de analista", AnalystActionBonus));
            }
            else if (input.HasKeywords)
            {
                parts.Add(new NewsScorePart("Palabras clave de mercado", KeywordBonus));
            }

            return (parts.Sum(p => p.Points), parts);
        }

        /// <summary>
        /// Medios distintos de una historia para la puntuación: familia del medio → peso (Bloomberg, FT y Reuters 2;
        /// Expansión y El Economista 1,5; el resto 1)
        /// </summary>
        public static Dictionary<string, decimal> MediaWeights(IEnumerable<(string? SourceKey, string Publisher)> articles)
        {
            var result = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var (sourceKey, publisher) in articles)
            {
                var entity = NewsSourceCatalog.Find(sourceKey);
                var weight = entity is { Kind: NewsEntityKind.InternationalPress or NewsEntityKind.SpanishPress } ? entity.Weight : OtherPublisherWeight;
                var family = entity?.Key ?? PublisherFamily(publisher);
                if (!result.TryGetValue(family, out var current) || current < weight)
                {
                    result[family] = weight;
                }
            }

            return result;
        }

        /// <summary>
        /// Familia de un medio: las ediciones y redistribuidores del mismo grupo (Yahoo Finance Canada, Yahoo! Finance
        /// Australia, MSN…) cuentan como un solo medio
        /// </summary>
        public static string PublisherFamily(string? publisher)
        {
            var folded = Regex.Replace(Fold(publisher), @"[^\p{L}\p{N}.& ]+", " ").Trim();
            foreach (var (key, family) in PublisherFamilies)
            {
                if (folded.Contains(key))
                {
                    return family;
                }
            }

            var words = folded.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            while (words.Count > 1 && RegionWords.Contains(words[^1]))
            {
                words.RemoveAt(words.Count - 1);
            }

            return string.Join(' ', words);
        }

        /// <summary>
        /// Resumen que vale la pena traducir (RF-13): vacío si no lo hay o si solo repite el titular (Google News pone el
        /// titular y el medio como resumen)
        /// </summary>
        public static string? UsefulSummary(string? summary, string? title)
        {
            if (string.IsNullOrWhiteSpace(summary))
            {
                return null;
            }

            var foldedSummary = Fold(summary).Trim();
            var foldedTitle = Fold(title).Trim();
            return foldedTitle.Length > 0 && (foldedSummary.StartsWith(foldedTitle) || foldedTitle.StartsWith(foldedSummary))
                ? null
                : summary.Trim();
        }

        /// <summary>El medio es una agencia de notas de prensa (comunicado de la propia compañía)</summary>
        public static bool IsPressWire(string? publisher)
        {
            var folded = Fold(publisher);
            return PressWires.Any(folded.Contains);
        }

        /// <summary>El titular es una recomendación o un precio objetivo de un analista</summary>
        public static bool IsAnalystAction(string? title)
        {
            var folded = " " + Regex.Replace(Fold(title), @"[^\p{L}\p{N}$%]+", " ") + " ";
            return AnalystPatterns.Any(p => folded.Contains(" " + p));
        }

        /// <summary>
        /// Nombres propios que se repiten en titulares de varios medios distintos (spec, RF-12). Un nombre es una
        /// secuencia de 1 a 3 palabras con mayúscula que no aparecen en minúscula en ningún titular del día (así se
        /// descartan las palabras corrientes de los titulares en inglés, que van con mayúsculas), sin palabras vacías ni
        /// nombres que no son empresas. <paramref name="isKnown"/> descarta empresas y entidades ya conocidas.
        /// </summary>
        public static List<NewsRepeatedName> RepeatedNames(IReadOnlyList<(string Title, string Family)> titles, Func<string, bool> isKnown)
        {
            var tokenPattern = new Regex(@"[\p{L}][\p{L}\p{N}&'’.-]*");
            var lowercase = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (title, _) in titles)
            {
                foreach (Match token in tokenPattern.Matches(title))
                {
                    if (char.IsLower(token.Value[0]))
                    {
                        lowercase.Add(Fold(token.Value).TrimEnd('.'));
                    }
                }
            }

            bool IsCandidate(string token)
            {
                var folded = Fold(token).TrimEnd('.', '’', '\'');
                // Las palabras económicas corrientes («Stocks», «Bonds», «Mercados») abren muchos titulares con mayúscula; las
                // abreviaturas («J.P», «U.S») y las palabras de titular en inglés («Which», «Group», «Inc») no son nombres
                return token.Length >= 3 && char.IsUpper(token[0]) && !token.Contains('.') && !lowercase.Contains(folded)
                       && !StopWords.Contains(folded) && !NotCompanyNames.Contains(folded) && !CommonTitleWords.Contains(folded)
                       && !LegalForms.Contains(folded) && !folded.All(char.IsDigit) && !IsEconomic(token);
            }

            var found = new Dictionary<string, (string Name, HashSet<string> Families, List<string> Titles)>(StringComparer.Ordinal);
            foreach (var (title, family) in titles)
            {
                // Sin el posesivo inglés: «JPMorgan’s» es JPMorgan
                var tokens = tokenPattern.Matches(title)
                    .Select(m => Regex.Replace(m.Value, "['’]s$", string.Empty).TrimEnd('.', '’', '\''))
                    .ToList();
                var phrases = new HashSet<string>(StringComparer.Ordinal);
                for (var start = 0; start < tokens.Count; start++)
                {
                    for (var length = 1; length <= 3 && start + length <= tokens.Count; length++)
                    {
                        var words = tokens.Skip(start).Take(length).ToList();
                        if (!words.All(IsCandidate))
                        {
                            break;
                        }

                        phrases.Add(string.Join(' ', words));
                    }
                }

                foreach (var phrase in phrases)
                {
                    var key = Fold(phrase);
                    if (NotCompanyNames.Contains(key) || isKnown(phrase))
                    {
                        continue;
                    }

                    if (!found.TryGetValue(key, out var entry))
                    {
                        entry = (phrase, new HashSet<string>(StringComparer.Ordinal), new List<string>());
                        found[key] = entry;
                    }

                    if (entry.Families.Add(family) && entry.Titles.Count < 3)
                    {
                        entry.Titles.Add(title);
                    }
                }
            }

            var chosen = new List<NewsRepeatedName>();
            foreach (var entry in found.Values
                         .Where(e => e.Families.Count >= RepeatedNameMinPublishers)
                         .OrderByDescending(e => e.Families.Count)
                         .ThenByDescending(e => e.Name.Split(' ').Length))
            {
                // Un nombre dentro de otro ya elegido con la misma presencia no se repite («Banco Sabadell» y «Sabadell»)
                var folded = Fold(entry.Name);
                if (chosen.Any(c => (Fold(c.Name).Contains(folded) || folded.Contains(Fold(c.Name))) && c.Publishers >= entry.Families.Count - 1))
                {
                    continue;
                }

                chosen.Add(new NewsRepeatedName(entry.Name, entry.Families.Count, entry.Titles));
                if (chosen.Count >= MaxRepeatedNames)
                {
                    break;
                }
            }

            return chosen;
        }

        /// <summary>Quita etiquetas y entidades HTML, une espacios y recorta</summary>
        public static string? CleanSummary(string? html, string title)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return null;
            }

            var text = Regex.Replace(html, "<[^>]+>", " ");
            text = System.Net.WebUtility.HtmlDecode(text);
            text = Regex.Replace(text, @"\s+", " ").Trim();
            if (text.Length == 0)
            {
                return null;
            }

            // Google News repite el titular y el medio en la descripción: no aporta nada
            var foldedText = Fold(text);
            var foldedTitle = Fold(title);
            if (foldedTitle.Length > 0 && (foldedText.StartsWith(foldedTitle) || foldedTitle.StartsWith(foldedText)))
            {
                return null;
            }

            return Truncate(text, MaxSummaryLength);
        }

        public static string Truncate(string text, int max) =>
            text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
    }
}
