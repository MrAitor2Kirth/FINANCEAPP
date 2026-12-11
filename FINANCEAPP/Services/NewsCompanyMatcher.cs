using System.Text.RegularExpressions;

namespace FINANCEAPP.Services
{
    /// <summary>Empresa o valor de seguimiento que se busca en las noticias (SPEC-26-01, RF-6)</summary>
    public sealed class NewsCompanyTarget
    {
        /// <summary>Empresa de /companies; vacío si es un valor de seguimiento o del catálogo</summary>
        public int? CompanyId { get; init; }

        /// <summary>Símbolo de un valor de seguimiento o ticker del catálogo; vacío si es una empresa tuya</summary>
        public string? Symbol { get; init; }

        public string Name { get; init; } = string.Empty;
        public string? Ticker { get; init; }
        public string? CountryCode { get; init; }

        /// <summary>Tiene inversión abierta (TotalInvestedInitial &gt; 0, como en /companies)</summary>
        public bool IsInvested { get; init; }

        /// <summary>Empresa del catálogo de mercado que no tienes ni sigues (bloque «Fuera de tu cartera»)</summary>
        public bool IsCatalog { get; init; }

        /// <summary>Clave para no repetirla: «c:{Id}» o «s:{SÍMBOLO}»</summary>
        public string Key => CompanyId.HasValue ? $"c:{CompanyId}" : $"s:{Symbol}";

        internal List<string> Terms { get; set; } = new();
        internal List<(string Folded, Regex Pattern)> Patterns { get; set; } = new();
    }

    /// <summary>
    /// Detecta en un titular y su resumen tus empresas, tus valores de seguimiento y las empresas del catálogo
    /// (SPEC-26-01, RF-6). Las expresiones se preparan una vez; antes de aplicarlas se mira si el texto contiene el
    /// término sin distinguir mayúsculas, para que los 777 nombres del catálogo no frenen la descarga.
    /// </summary>
    public sealed class NewsCompanyMatcher
    {
        // Nombres del catálogo que son palabras corrientes en los titulares en inglés: solo cuentan con su forma completa
        private static readonly HashSet<string> AmbiguousNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Target", "Block", "Match", "Ball", "Gap", "Progressive", "Southern", "Booking", "Public", "General", "Visa",
            "Apple", "Amazon", "Shell", "Orange", "Next", "Signet", "Insulet", "Coherent", "Smart", "Global", "Equity",
            "Allstate", "Paramount", "Fortune", "Lennar", "Masco", "Pool", "Corning", "Waters", "Xylem", "Ventas", "Edison",
            "Entergy", "Evergy", "Air", "Delta", "United", "American", "First", "Fifth", "Regions", "Huntington", "Monster",
            "Ross", "Dover", "Hershey", "Hubbell", "Nucor", "Prologis", "Sempra", "Teradyne", "Trimble", "Vistra"
        };

        private readonly List<NewsCompanyTarget> _targets;

        public NewsCompanyMatcher(IEnumerable<NewsCompanyTarget> targets)
        {
            _targets = targets.ToList();
            foreach (var target in _targets)
            {
                target.Terms = target.IsCatalog ? CatalogTerms(target) : NewsRules.CompanyTerms(target.Name, target.Ticker);
                target.Patterns = target.Terms.Select(term => (NewsRules.Fold(term), BuildPattern(term))).ToList();
                if (target.IsCatalog && !string.IsNullOrWhiteSpace(target.Ticker))
                {
                    // El ticker del catálogo solo cuenta escrito como «(NVDA)» o «NASDAQ:NVDA»
                    var ticker = Regex.Escape(target.Ticker.Split('.')[0].ToUpperInvariant());
                    if (ticker.Length >= 2)
                    {
                        target.Patterns.Add((NewsRules.Fold(target.Ticker.Split('.')[0]), new Regex($@"(\({ticker}\)|:\s?{ticker}\b)")));
                    }
                }
            }
        }

        public IReadOnlyList<NewsCompanyTarget> Targets => _targets;

        public List<NewsCompanyTarget> Match(string? title, string? summary)
        {
            var text = NewsRules.RemoveDiacritics($"{title} {summary}");
            var folded = text.ToLowerInvariant();
            return _targets.Where(t => t.Patterns.Any(p => folded.Contains(p.Folded) && p.Pattern.IsMatch(text))).ToList();
        }

        /// <summary>Términos de una empresa del catálogo: solo el nombre completo sin forma jurídica (y nunca uno ambiguo)</summary>
        private static List<string> CatalogTerms(NewsCompanyTarget target)
        {
            var full = NewsRules.CompanyTerms(target.Name, null).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(full) || full.Length < 4 || AmbiguousNames.Contains(full))
            {
                return new List<string>();
            }

            return new List<string> { full };
        }

        /// <summary>Palabra completa respetando las mayúsculas, tal como se escribe o todo en mayúsculas (sin tildes)</summary>
        private static Regex BuildPattern(string term)
        {
            var plain = NewsRules.RemoveDiacritics(term.Trim());
            var variants = new[] { plain, plain.ToUpperInvariant() }.Distinct().Select(Regex.Escape);
            return new Regex($@"(?<![\p{{L}}\p{{N}}])({string.Join("|", variants)})(?![\p{{L}}\p{{N}}])");
        }
    }
}
