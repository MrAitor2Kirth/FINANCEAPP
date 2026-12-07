namespace FINANCEAPP.Services
{
    /// <summary>Fuente oficial de la que se descarga una serie (SPEC-24-01, RF-3)</summary>
    public enum MacroSource
    {
        /// <summary>FRED, Reserva Federal de St. Louis (necesita clave gratuita)</summary>
        Fred,

        /// <summary>Portal de datos del BCE (sin clave)</summary>
        Ecb,

        /// <summary>API de series temporales del Banco de Japón (sin clave)</summary>
        Boj
    }

    /// <summary>Tipo de indicador: decide cómo se muestra, se compara y qué avisos genera</summary>
    public enum MacroIndicatorKind
    {
        Balance,
        Rate,
        M2,
        Bond,
        Spread
    }

    /// <summary>Frecuencia de publicación de la serie</summary>
    public enum MacroFrequency
    {
        Daily,
        Weekly,
        Monthly
    }

    /// <summary>Zona del panel de política monetaria (una ficha por zona)</summary>
    /// <param name="Key">Segmento de la ruta /macro/{zona}</param>
    /// <param name="Name">Nombre de la zona</param>
    /// <param name="BankName">Nombre del banco central (o «Prima de riesgo» en España)</param>
    /// <param name="ShortName">Nombre corto para la línea de fases de Inicio</param>
    public sealed record MacroZone(string Key, string Name, string BankName, string ShortName);

    /// <summary>
    /// Indicador del catálogo (SPEC-24-01, RF-3)
    /// </summary>
    /// <param name="Index">Posición fija en el catálogo (identificador de la serie en la comparación del gráfico)</param>
    /// <param name="Key">Clave guardada en la BD (MacroSeriesPoints.IndicatorKey)</param>
    /// <param name="Zone">Clave de la zona</param>
    /// <param name="Kind">Tipo de indicador</param>
    /// <param name="Name">Nombre que se muestra (pestaña y comparación)</param>
    /// <param name="Subject">Sujeto de los textos de los avisos («El balance de la Fed»)</param>
    /// <param name="Source">Fuente de la serie</param>
    /// <param name="DefaultSeriesId">Serie por defecto en la fuente (FRED: id; BCE: «flujo/clave»; BoJ: «bd/código»)</param>
    /// <param name="Frequency">Frecuencia de la serie</param>
    /// <param name="SourceUnit">Unidad de la fuente, en español, para el tooltip</param>
    /// <param name="ToTrillions">Factor que pasa la unidad de la fuente a billones (balances y M2); 1 en el resto</param>
    /// <param name="Currency">Divisa de los balances y M2; vacío en tipos, bonos y prima</param>
    /// <param name="RateAlerts">Si avisa de los cambios de tipos (no el tipo interbancario de Japón)</param>
    public sealed record MacroIndicator(
        int Index,
        string Key,
        string Zone,
        MacroIndicatorKind Kind,
        string Name,
        string Subject,
        MacroSource Source,
        string DefaultSeriesId,
        MacroFrequency Frequency,
        string SourceUnit,
        decimal ToTrillions,
        string Currency,
        bool RateAlerts)
    {
        /// <summary>La prima se calcula al leer con los dos bonos: no se descarga</summary>
        public bool IsDownloaded => Kind != MacroIndicatorKind.Spread;

        /// <summary>Balances y M2 se comparan en base 100; tipos, bonos y prima en su valor real (segundo eje)</summary>
        public bool IsLevel => Kind is MacroIndicatorKind.Rate or MacroIndicatorKind.Bond or MacroIndicatorKind.Spread;

        /// <summary>Nombre de la fuente para la pantalla</summary>
        public string SourceName => Source switch
        {
            MacroSource.Ecb => "BCE",
            MacroSource.Boj => "Banco de Japón",
            _ => "FRED"
        };
    }

    /// <summary>
    /// Catálogo fijo de zonas e indicadores (SPEC-24-01, RF-3). Las series de FRED se comprobaron el 03/12/2026; el M2
    /// de la zona euro y de Japón sale del BCE y del Banco de Japón porque en FRED dejó de actualizarse en 2017.
    /// </summary>
    public static class MacroIndicatorCatalog
    {
        public const string ZoneUs = "us";
        public const string ZoneEuro = "euro";
        public const string ZoneJapan = "japan";
        public const string ZoneSpain = "spain";

        public const string SpainBondKey = "spain.bond10";
        public const string GermanyBondKey = "spain.bund10";
        public const string SpreadKey = "spain.spread";

        public static readonly IReadOnlyList<MacroZone> Zones = new[]
        {
            new MacroZone(ZoneUs, "EE. UU.", "Reserva Federal (Fed)", "Fed"),
            new MacroZone(ZoneEuro, "Zona euro", "Banco Central Europeo (BCE)", "BCE"),
            new MacroZone(ZoneJapan, "Japón", "Banco de Japón (BoJ)", "BoJ"),
            new MacroZone(ZoneSpain, "España", "Prima de riesgo", "España")
        };

        public static readonly IReadOnlyList<MacroIndicator> Indicators = new[]
        {
            new MacroIndicator(0, "us.balance", ZoneUs, MacroIndicatorKind.Balance, "Balance de la Fed", "El balance de la Fed",
                MacroSource.Fred, "WALCL", MacroFrequency.Weekly, "millones de USD", 0.000001m, "USD", false),
            new MacroIndicator(1, "us.rate", ZoneUs, MacroIndicatorKind.Rate, "Tipo oficial de la Fed", "La Fed",
                MacroSource.Fred, "DFEDTARU", MacroFrequency.Daily, "%", 1m, string.Empty, true),
            new MacroIndicator(2, "us.m2", ZoneUs, MacroIndicatorKind.M2, "M2 de EE. UU.", "El M2 de EE. UU.",
                MacroSource.Fred, "M2SL", MacroFrequency.Monthly, "miles de millones de USD", 0.001m, "USD", false),
            new MacroIndicator(3, "euro.balance", ZoneEuro, MacroIndicatorKind.Balance, "Balance del Eurosistema", "El balance del BCE",
                MacroSource.Fred, "ECBASSETSW", MacroFrequency.Weekly, "millones de EUR", 0.000001m, "EUR", false),
            new MacroIndicator(4, "euro.rate", ZoneEuro, MacroIndicatorKind.Rate, "Tipo de la facilidad de depósito", "El BCE",
                MacroSource.Fred, "ECBDFR", MacroFrequency.Daily, "%", 1m, string.Empty, true),
            new MacroIndicator(5, "euro.m2", ZoneEuro, MacroIndicatorKind.M2, "M2 de la zona euro", "El M2 de la zona euro",
                MacroSource.Ecb, "BSI/M.U2.Y.V.M20.X.1.U2.2300.Z01.E", MacroFrequency.Monthly, "millones de EUR", 0.000001m, "EUR", false),
            new MacroIndicator(6, "japan.balance", ZoneJapan, MacroIndicatorKind.Balance, "Balance del Banco de Japón", "El balance del Banco de Japón",
                MacroSource.Fred, "JPNASSETS", MacroFrequency.Monthly, "cientos de millones de JPY", 0.0001m, "JPY", false),
            new MacroIndicator(7, "japan.rate", ZoneJapan, MacroIndicatorKind.Rate, "Tipo interbancario a corto plazo", "El tipo interbancario de Japón",
                MacroSource.Fred, "IRSTCI01JPM156N", MacroFrequency.Monthly, "%", 1m, string.Empty, false),
            new MacroIndicator(8, "japan.m2", ZoneJapan, MacroIndicatorKind.M2, "M2 de Japón", "El M2 de Japón",
                MacroSource.Boj, "MD02/MAM1XAM2M2MO", MacroFrequency.Monthly, "cientos de millones de JPY", 0.0001m, "JPY", false),
            new MacroIndicator(9, SpreadKey, ZoneSpain, MacroIndicatorKind.Spread, "Prima de riesgo de España", "La prima de riesgo de España",
                MacroSource.Fred, string.Empty, MacroFrequency.Monthly, "puntos básicos", 1m, string.Empty, false),
            new MacroIndicator(10, SpainBondKey, ZoneSpain, MacroIndicatorKind.Bond, "Bono a 10 años de España", "El bono a 10 años de España",
                MacroSource.Fred, "IRLTLT01ESM156N", MacroFrequency.Monthly, "%", 1m, string.Empty, false),
            new MacroIndicator(11, GermanyBondKey, ZoneSpain, MacroIndicatorKind.Bond, "Bono a 10 años de Alemania", "El bono a 10 años de Alemania",
                MacroSource.Fred, "IRLTLT01DEM156N", MacroFrequency.Monthly, "%", 1m, string.Empty, false)
        };

        /// <summary>Indicador por clave, o null</summary>
        public static MacroIndicator? Find(string? key) =>
            Indicators.FirstOrDefault(i => string.Equals(i.Key, key, StringComparison.OrdinalIgnoreCase));

        /// <summary>Indicador por posición, o null</summary>
        public static MacroIndicator? FindByIndex(int index) => Indicators.FirstOrDefault(i => i.Index == index);

        /// <summary>Zona por clave, o null</summary>
        public static MacroZone? FindZone(string? key) =>
            Zones.FirstOrDefault(z => string.Equals(z.Key, key, StringComparison.OrdinalIgnoreCase));

        /// <summary>Indicadores de una zona, en el orden del catálogo</summary>
        public static IReadOnlyList<MacroIndicator> ForZone(string zone) =>
            Indicators.Where(i => i.Zone == zone).ToList();

        /// <summary>Balance de una zona (no hay en España)</summary>
        public static MacroIndicator? BalanceOf(string zone) =>
            Indicators.FirstOrDefault(i => i.Zone == zone && i.Kind == MacroIndicatorKind.Balance);

        /// <summary>Tipo de una zona (para superponerlo en el balance)</summary>
        public static MacroIndicator? RateOf(string zone) =>
            Indicators.FirstOrDefault(i => i.Zone == zone && i.Kind == MacroIndicatorKind.Rate);
    }
}
