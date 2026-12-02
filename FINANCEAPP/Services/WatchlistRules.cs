using System.Globalization;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Reglas de las listas de seguimiento (SPEC-01-13): literales de la dirección del objetivo, límites y los cálculos
    /// que se pintan (variación del día, distancia al objetivo, objetivo alcanzado y formato del precio).
    /// </summary>
    public static class WatchlistRules
    {
        /// <summary>Objetivo que se cumple cuando el precio sube hasta él o por encima (precio ≥ objetivo)</summary>
        public const string Above = "Encima";

        /// <summary>Objetivo que se cumple cuando el precio baja hasta él o por debajo (precio ≤ objetivo)</summary>
        public const string Below = "Debajo";

        /// <summary>Máximo de listas</summary>
        public const int MaxLists = 20;

        /// <summary>Máximo de valores por lista</summary>
        public const int MaxItemsPerList = 50;

        /// <summary>Longitud máxima del nombre de una lista</summary>
        public const int MaxListNameLength = 60;

        /// <summary>Longitud máxima del símbolo</summary>
        public const int MaxSymbolLength = 20;

        /// <summary>Longitud máxima del nombre a mostrar de un valor</summary>
        public const int MaxDisplayNameLength = 100;

        /// <summary>Al volver a Inicio no se repite la descarga de un valor intentado hace menos de este tiempo</summary>
        public static readonly TimeSpan MinRefreshInterval = TimeSpan.FromMinutes(1);

        /// <summary>Texto visible de una dirección</summary>
        public static string DirectionLabel(string? direction) => direction switch
        {
            Above => "Por encima",
            Below => "Por debajo",
            _ => string.Empty
        };

        /// <summary>Si el texto es una de las dos direcciones válidas</summary>
        public static bool IsValidDirection(string? direction) => direction == Above || direction == Below;

        /// <summary>Símbolo normalizado: sin espacios y en mayúsculas</summary>
        public static string NormalizeSymbol(string? symbol) =>
            string.Concat((symbol ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

        /// <summary>Clave de comparación de nombres de lista: sin espacios al principio o al final y sin distinguir mayúsculas</summary>
        public static string NameKey(string? name) => (name ?? string.Empty).Trim().ToUpperInvariant();

        /// <summary>Variación del día en %; null sin precio o sin cierre anterior válido</summary>
        public static decimal? ChangePercent(decimal? price, decimal? previousClose) =>
            price.HasValue && previousClose.HasValue && previousClose.Value != 0
                ? (price.Value - previousClose.Value) / previousClose.Value * 100m
                : null;

        /// <summary>Distancia al objetivo en % = (objetivo − precio) ÷ precio × 100; null sin objetivo o sin precio</summary>
        public static decimal? TargetDistancePercent(decimal? price, decimal? target) =>
            price.HasValue && price.Value > 0 && target.HasValue
                ? (target.Value - price.Value) / price.Value * 100m
                : null;

        /// <summary>Si el precio ha alcanzado el objetivo en su dirección; sin precio, sin objetivo o sin dirección, no</summary>
        public static bool IsTargetReached(decimal? price, decimal? target, string? direction)
        {
            if (!price.HasValue || !target.HasValue)
            {
                return false;
            }

            return direction switch
            {
                Above => price.Value >= target.Value,
                Below => price.Value <= target.Value,
                _ => false
            };
        }

        /// <summary>Decimales con que se muestra un precio: 2 si es ≥ 10 y 4 si es menor (divisas, peniques)</summary>
        public static int PriceDecimals(decimal value) => Math.Abs(value) >= 10m ? 2 : 4;

        /// <summary>
        /// Precio con sus decimales y la divisa de Yahoo: los códigos en mayúsculas usan el símbolo de siempre
        /// (CurrencyFormatter); otros (p. ej. GBp, peniques) se muestran tal cual; sin divisa, solo el número.
        /// </summary>
        public static string FormatPrice(decimal value, string? currency)
        {
            var decimals = PriceDecimals(value);
            if (string.IsNullOrWhiteSpace(currency))
            {
                return value.ToString("N" + decimals, CultureInfo.CurrentCulture);
            }

            var code = currency.Trim();
            return code == code.ToUpperInvariant()
                ? CurrencyFormatter.Format(value, code, decimals)
                : $"{value.ToString("N" + decimals, CultureInfo.CurrentCulture)} {code}";
        }

        /// <summary>Porcentaje con signo y 2 decimales (p. ej. +1,25 %)</summary>
        public static string FormatPercent(decimal value) =>
            $"{(value > 0 ? "+" : string.Empty)}{value.ToString("N2", CultureInfo.CurrentCulture)} %";
    }
}
