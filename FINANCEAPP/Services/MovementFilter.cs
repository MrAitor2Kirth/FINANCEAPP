using System.Globalization;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Filtro de los movimientos de Banco, Fondos, Activos refugio e Inmuebles (SPEC-27-01, RF-23, cambio 24/12/2026):
    /// tipo, categoría (Inmuebles), Desde/Hasta y texto. Solo oculta filas: los saldos y totales no cambian.
    /// </summary>
    public sealed record MovementFilter(string Type = "", string Category = "", DateTime? From = null, DateTime? To = null, string Text = "")
    {
        public static readonly MovementFilter Empty = new();

        private static readonly CompareInfo Compare = CultureInfo.GetCultureInfo("es-ES").CompareInfo;

        public bool IsActive => Type.Length > 0 || Category.Length > 0 || From.HasValue || To.HasValue || !string.IsNullOrWhiteSpace(Text);

        /// <summary>Filas que cumplen el filtro, en el mismo orden. El texto no distingue mayúsculas ni tildes.</summary>
        public List<T> Apply<T>(IEnumerable<T> rows, Func<T, string> type, Func<T, DateTime> date, Func<T, string> text, Func<T, string?>? category = null)
        {
            var search = Text.Trim();
            return rows.Where(r =>
                    (Type.Length == 0 || type(r) == Type)
                    && (Category.Length == 0 || category == null || category(r) == Category)
                    && (!From.HasValue || date(r).Date >= From.Value.Date)
                    && (!To.HasValue || date(r).Date <= To.Value.Date)
                    && (search.Length == 0 || Compare.IndexOf(text(r) ?? string.Empty, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))
                .ToList();
        }

        /// <summary>Texto en el que se busca: descripción (si hay), tipo e importe como se ve y sin formato</summary>
        public static string SearchText(string type, decimal amount, params string?[] extra) =>
            string.Join(" ", extra.Where(e => !string.IsNullOrWhiteSpace(e)).Append(type)
                .Append(amount.ToString("C")).Append(amount.ToString("0.##", CultureInfo.InvariantCulture)).Append(amount.ToString("0.##", CultureInfo.GetCultureInfo("es-ES"))));
    }
}
