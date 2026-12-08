using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Fila de la tarjeta «Tipos de cambio» de Configuración: una divisa en uso distinta de la base
    /// </summary>
    public class ExchangeRateRow
    {
        /// <summary>Divisa de origen (por ejemplo USD)</summary>
        public string CurrencyCode { get; set; } = string.Empty;

        /// <summary>Divisa base actual</summary>
        public string BaseCurrencyCode { get; set; } = string.Empty;

        /// <summary>Número de empresas que usan esa divisa</summary>
        public int CompaniesCount { get; set; }

        /// <summary>Tipo actual guardado; nulo si todavía no hay</summary>
        public ExchangeRate? Rate { get; set; }
    }

    /// <summary>
    /// Resultado de actualizar o guardar un tipo de cambio
    /// </summary>
    /// <summary>
    /// Operación en otra divisa sin tipo de cambio guardado, con el tipo propuesto (SPEC-01-09, RF-6)
    /// </summary>
    public class MissingOperationRate
    {
        public int OperationId { get; set; }

        public DateTime Date { get; set; }

        public string CompanyName { get; set; } = string.Empty;

        public string Type { get; set; } = string.Empty;

        public decimal Amount { get; set; }

        /// <summary>Divisa de la operación</summary>
        public string CurrencyCode { get; set; } = string.Empty;

        /// <summary>Divisa base a la que se convierte</summary>
        public string BaseCurrencyCode { get; set; } = string.Empty;

        /// <summary>Cierre del par en la fecha de la operación; null si no hay histórico</summary>
        public decimal? ProposedRate { get; set; }
    }

    public class ExchangeRateResult
    {
        /// <summary>True si el tipo se guardó</summary>
        public bool Success { get; set; }

        /// <summary>Motivo del fallo en español</summary>
        public string? Error { get; set; }

        /// <summary>Tipo guardado (si Success)</summary>
        public ExchangeRate? Rate { get; set; }

        public static ExchangeRateResult Ok(ExchangeRate rate) => new() { Success = true, Rate = rate };

        public static ExchangeRateResult Fail(string error) => new() { Success = false, Error = error };
    }

    /// <summary>
    /// Totales de las empresas convertidos a la divisa base con el tipo actual
    /// </summary>
    public class ConvertedCompanyTotals
    {
        /// <summary>Divisa base de los importes</summary>
        public string BaseCurrencyCode { get; set; } = CurrencyFormatter.DefaultCurrency;

        /// <summary>Suma del total invertido inicial</summary>
        public decimal InvestedInitial { get; set; }

        /// <summary>Suma del valor actual (precio en vivo o manual por acciones)</summary>
        public decimal CurrentValue { get; set; }

        /// <summary>Suma de los dividendos</summary>
        public decimal Dividends { get; set; }

        /// <summary>Empresas incluidas en los totales (divisa base o con tipo)</summary>
        public List<CompanyDetail> Included { get; set; } = new();

        /// <summary>Empresas en otra divisa sin tipo actual: quedan fuera de los totales</summary>
        public int MissingRateCompanies { get; set; }

        /// <summary>
        /// Inversión inicial convertida a la divisa base (sin redondear) de cada empresa incluida,
        /// por Id de empresa (SPEC-01-06: peso de cada empresa en la cartera)
        /// </summary>
        public Dictionary<int, decimal> InitialByCompanyId { get; set; } = new();
    }

    /// <summary>
    /// Totales del histórico de ventas convertidos a la divisa base con los tipos guardados (SPEC-02-05)
    /// </summary>
    public class ConvertedSaleTotals
    {
        /// <summary>Divisa base de los importes</summary>
        public string BaseCurrencyCode { get; set; } = CurrencyFormatter.DefaultCurrency;

        /// <summary>Suma del importe vendido</summary>
        public decimal Amount { get; set; }

        /// <summary>Suma de las comisiones</summary>
        public decimal Commission { get; set; }

        /// <summary>Suma del beneficio</summary>
        public decimal Profit { get; set; }

        /// <summary>Coste de lo vendido: importe de las compras cerradas con su comisión, convertido (SPEC-02-05, cambio 08/12/2026)</summary>
        public decimal Cost { get; set; }

        /// <summary>Rentabilidad media ponderada: beneficio ÷ coste × 100; null sin coste (SPEC-02-05, cambio 08/12/2026)</summary>
        public decimal? WeightedReturnPercent { get; set; }

        /// <summary>Ventas en otra divisa sin tipo actual: quedan fuera de los totales</summary>
        public int MissingRateSales { get; set; }

        /// <summary>Ventas en otra divisa convertidas con los tipos guardados en la venta y en sus compras (SPEC-02-05)</summary>
        public int ConvertedSales { get; set; }

        /// <summary>Ventas en otra divisa en las que algún tipo no estaba guardado y se usó el tipo actual (SPEC-02-05)</summary>
        public int ApproximateSales { get; set; }
    }

    /// <summary>
    /// Una venta del histórico convertida a la divisa base (SPEC-01-11). En la divisa de la empresa,
    /// cobrado neto − coste = beneficio guardado; convertido, cada parte usa su tipo guardado (SPEC-02-05).
    /// </summary>
    public class ConvertedSale
    {
        public int SaleHistoryId { get; set; }
        public int? CompanyId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public DateTime SaleDate { get; set; }

        /// <summary>Acciones vendidas</summary>
        public decimal Shares { get; set; }

        /// <summary>true si la venta es en otra divisa distinta de la base</summary>
        public bool IsForeign { get; set; }

        /// <summary>true si algún tipo guardado faltaba y se usó el actual (o no había compras enlazadas)</summary>
        public bool Approximate { get; set; }

        /// <summary>true si no hay ningún tipo: la venta no se puede convertir y queda fuera</summary>
        public bool MissingRate { get; set; }

        /// <summary>Importe de la venta convertido</summary>
        public decimal Amount { get; set; }

        /// <summary>Comisiones convertidas (la de la Venta y las de sus compras cerradas)</summary>
        public decimal Commission { get; set; }

        /// <summary>Coste en la divisa de la empresa: importe de las compras cerradas con su comisión</summary>
        public decimal CostOriginal { get; set; }

        /// <summary>Cobrado neto en la divisa de la empresa: importe − comisión de la Venta</summary>
        public decimal NetProceedsOriginal { get; set; }

        /// <summary>Coste convertido con el tipo de cada compra cerrada</summary>
        public decimal Cost { get; set; }

        /// <summary>Cobrado neto convertido con el tipo de la Venta</summary>
        public decimal NetProceeds { get; set; }

        /// <summary>Resultado realizado convertido</summary>
        public decimal Profit => NetProceeds - Cost;

        /// <summary>Compras cerradas por la venta (vacío en ventas sin compras enlazadas)</summary>
        public List<ConvertedSaleLot> Lots { get; set; } = new();
    }

    /// <summary>
    /// Una compra cerrada por una venta, con su coste (importe con comisión) en la divisa de la empresa y convertido
    /// </summary>
    public class ConvertedSaleLot
    {
        public int OperationId { get; set; }
        public DateTime Date { get; set; }
        public decimal Shares { get; set; }
        public decimal CostOriginal { get; set; }
        public decimal Cost { get; set; }
    }

    /// <summary>
    /// Una línea de la ventana «Detalles»: concepto, importe original y, si hay tipo, importe convertido
    /// </summary>
    public class ExchangeDetailLine
    {
        public string Label { get; set; } = string.Empty;
        public string Original { get; set; } = string.Empty;
        public string? Converted { get; set; }
    }

    /// <summary>
    /// Datos de la ventana «Detalles» de una operación, una venta o una empresa
    /// </summary>
    public class ExchangeDetails
    {
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string OriginalCurrencyCode { get; set; } = string.Empty;
        public string? TargetCurrencyCode { get; set; }

        /// <summary>True si la divisa es la base: la ventana muestra una sola columna de importes, sin tipo ni conversión</summary>
        public bool IsBaseCurrency { get; set; }

        /// <summary>True si hay un tipo (guardado o actual) con el que convertir</summary>
        public bool HasRate { get; set; }

        /// <summary>Texto del tipo, por ejemplo «1 USD = 0,92 EUR»</summary>
        public string? RateText { get; set; }

        /// <summary>Procedencia del tipo: guardado en la operación, actual (con origen y fecha) o ninguno</summary>
        public string? RateNote { get; set; }

        public List<ExchangeDetailLine> Lines { get; set; } = new();
    }

    /// <summary>
    /// Servicio de tipos de cambio (SPEC-01-03): tipos actuales, conversión, totales convertidos y «Detalles»
    /// </summary>
    public interface IExchangeRateService
    {
        /// <summary>Divisas en uso por las empresas distintas de la base, con su tipo actual si existe</summary>
        Task<List<ExchangeRateRow>> GetRowsAsync();

        /// <summary>Tipo actual de la divisa respecto a la divisa base actual; nulo si no hay</summary>
        Task<ExchangeRate?> GetCurrentRateAsync(string? currencyCode);

        /// <summary>Pide el tipo a Yahoo (par directo o inverso) y lo guarda con origen Yahoo</summary>
        Task<ExchangeRateResult> RefreshAsync(string currencyCode);

        /// <summary>Actualiza uno a uno los tipos de las divisas en uso; avisa tras cada una y devuelve cuántas salieron bien</summary>
        Task<int> RefreshAllAsync(Func<string, ExchangeRateResult, Task>? onResult = null);

        /// <summary>Guarda un tipo escrito a mano (debe ser mayor que 0)</summary>
        Task<ExchangeRateResult> SaveManualAsync(string currencyCode, decimal rate);

        /// <summary>Totales de las empresas dadas convertidos a la divisa base con el tipo actual</summary>
        Task<ConvertedCompanyTotals> GetConvertedTotalsAsync(IEnumerable<CompanyDetail> companies);

        /// <summary>
        /// Número de operaciones en una divisa distinta de la base sin tipo de cambio guardado (SPEC-01-09, RF-6)
        /// </summary>
        Task<int> CountMissingOperationRatesAsync();

        /// <summary>
        /// Operaciones sin tipo guardado con el tipo propuesto: el cierre del par en su fecha, del histórico diario de
        /// tipos (se descarga lo que falte). No guarda nada (SPEC-01-09, RF-6).
        /// </summary>
        Task<List<MissingOperationRate>> GetMissingOperationRatesAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Guarda en una transacción el tipo de cada operación indicada que siga sin tipo (solo <c>ExchangeRate</c> y
        /// <c>ExchangeRateTo</c>; no cambia importes, movimientos bancarios ni el beneficio guardado de las ventas).
        /// Devuelve cuántas se guardaron (SPEC-01-09, RF-6).
        /// </summary>
        Task<int> SaveOperationRatesAsync(IReadOnlyDictionary<int, decimal> ratesByOperationId);

        /// <summary>
        /// Totales del histórico de ventas (importe, comisiones y beneficio) convertidos a la divisa base
        /// con el tipo guardado en la Venta y en cada compra cerrada (SPEC-02-05); si falta alguno se usa el
        /// tipo actual y la venta cuenta como aproximada. La divisa de cada venta es la de su empresa (EUR si no se encuentra).
        /// </summary>
        /// <param name="sales">Ventas del histórico</param>
        /// <param name="currencyByCompany">Divisa de cada empresa por Id</param>
        Task<ConvertedSaleTotals> GetConvertedSaleTotalsAsync(IEnumerable<SaleHistory> sales, IReadOnlyDictionary<int, string> currencyByCompany);

        /// <summary>
        /// Cada venta del histórico convertida a la divisa base con las mismas reglas que
        /// <see cref="GetConvertedSaleTotalsAsync"/> (SPEC-01-11): coste = importe de las compras cerradas con su
        /// comisión, cobrado neto = importe − comisión de la Venta, también en la divisa de la empresa y por lote.
        /// </summary>
        Task<List<ConvertedSale>> GetConvertedSalesAsync(IEnumerable<SaleHistory> sales, IReadOnlyDictionary<int, string> currencyByCompany);

        /// <summary>Datos de «Detalles» de una operación en otra divisa</summary>
        Task<ExchangeDetails> GetOperationDetailsAsync(Operation operation);

        /// <summary>Datos de «Detalles» de una venta del histórico</summary>
        Task<ExchangeDetails> GetSaleDetailsAsync(SaleHistory sale);

        /// <summary>Datos de «Detalles» de una empresa (invertido, valor actual y dividendos)</summary>
        Task<ExchangeDetails> GetCompanyDetailsAsync(CompanyDetail company);
    }
}
