using System.Globalization;
using FINANCEAPP.Data;
using FINANCEAPP.Models;
using Microsoft.EntityFrameworkCore;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación del servicio de tipos de cambio (SPEC-01-03)
    /// </summary>
    public class ExchangeRateService : IExchangeRateService
    {
        private readonly AppDbContext _context;
        private readonly IStockPriceService _stockPriceService;
        private readonly ICountryService _countryService;
        private readonly ICompanyService _companyService;
        private readonly ICurrencyHistoryService _currencyHistoryService;

        public ExchangeRateService(
            AppDbContext context,
            IStockPriceService stockPriceService,
            ICountryService countryService,
            ICompanyService companyService,
            ICurrencyHistoryService currencyHistoryService)
        {
            _context = context;
            _stockPriceService = stockPriceService;
            _countryService = countryService;
            _companyService = companyService;
            _currencyHistoryService = currencyHistoryService;
        }

        /// <summary>Convierte un importe con un tipo de cambio, redondeado a 2 decimales</summary>
        public static decimal Convert(decimal amount, decimal rate) =>
            Math.Round(amount * rate, 2, MidpointRounding.AwayFromZero);

        private async Task<string> GetBaseCurrencyCodeAsync() =>
            CurrencyFormatter.Normalize((await _countryService.GetBaseCurrencyAsync()).CurrencyCode);

        public async Task<List<ExchangeRateRow>> GetRowsAsync()
        {
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            var companies = await _companyService.GetAllAsync();
            var groups = companies
                .Select(c => CurrencyFormatter.Normalize(c.CurrencyCode))
                .Where(code => code != baseCurrency)
                .GroupBy(code => code)
                .OrderBy(g => g.Key)
                .ToList();

            var rates = await _context.ExchangeRates
                .AsNoTracking()
                .Where(r => r.BaseCurrencyCode == baseCurrency)
                .ToListAsync();

            return groups.Select(g => new ExchangeRateRow
            {
                CurrencyCode = g.Key,
                BaseCurrencyCode = baseCurrency,
                CompaniesCount = g.Count(),
                Rate = rates.FirstOrDefault(r => r.CurrencyCode == g.Key)
            }).ToList();
        }

        public async Task<ExchangeRate?> GetCurrentRateAsync(string? currencyCode)
        {
            var currency = CurrencyFormatter.Normalize(currencyCode);
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            if (currency == baseCurrency)
            {
                return null;
            }

            return await _context.ExchangeRates
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.CurrencyCode == currency && r.BaseCurrencyCode == baseCurrency);
        }

        public async Task<ExchangeRateResult> RefreshAsync(string currencyCode)
        {
            var currency = CurrencyFormatter.Normalize(currencyCode);
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            if (currency == baseCurrency)
            {
                return ExchangeRateResult.Fail("La divisa es la divisa base: no necesita tipo de cambio.");
            }

            decimal? rate = null;
            try
            {
                // Par directo (por ejemplo USDEUR=X: euros por dólar)
                var direct = await _stockPriceService.GetLatestPriceAsync($"{currency}{baseCurrency}=X");
                if (direct.HasValue && direct.Value > 0)
                {
                    rate = direct.Value;
                }
                else
                {
                    // Par inverso (por ejemplo EURUSD=X) y se invierte
                    var inverse = await _stockPriceService.GetLatestPriceAsync($"{baseCurrency}{currency}=X");
                    if (inverse.HasValue && inverse.Value > 0)
                    {
                        rate = 1m / inverse.Value;
                    }
                }
            }
            catch (Exception ex)
            {
                return ExchangeRateResult.Fail($"No se pudo consultar Yahoo Finance: {ex.Message}");
            }

            if (!rate.HasValue || rate.Value <= 0)
            {
                return ExchangeRateResult.Fail(
                    $"Yahoo Finance no devolvió el tipo {currency}/{baseCurrency}. Se conserva el anterior; puedes escribirlo a mano.");
            }

            return await SaveAsync(currency, baseCurrency, Math.Round(rate.Value, 6), ExchangeRate.SourceYahoo);
        }

        public async Task<int> RefreshAllAsync(Func<string, ExchangeRateResult, Task>? onResult = null)
        {
            var rows = await GetRowsAsync();
            var ok = 0;
            foreach (var row in rows)
            {
                var result = await RefreshAsync(row.CurrencyCode);
                if (result.Success)
                {
                    ok++;
                }
                if (onResult != null)
                {
                    await onResult(row.CurrencyCode, result);
                }
            }
            return ok;
        }

        public async Task<ExchangeRateResult> SaveManualAsync(string currencyCode, decimal rate)
        {
            if (rate <= 0)
            {
                return ExchangeRateResult.Fail("El tipo de cambio debe ser mayor que 0.");
            }

            var currency = CurrencyFormatter.Normalize(currencyCode);
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            if (currency == baseCurrency)
            {
                return ExchangeRateResult.Fail("La divisa es la divisa base: no necesita tipo de cambio.");
            }

            return await SaveAsync(currency, baseCurrency, Math.Round(rate, 6), ExchangeRate.SourceManual);
        }

        private async Task<ExchangeRateResult> SaveAsync(string currency, string baseCurrency, decimal rate, string source)
        {
            if (rate <= 0)
            {
                return ExchangeRateResult.Fail("El tipo de cambio debe ser mayor que 0.");
            }

            var existing = await _context.ExchangeRates
                .FirstOrDefaultAsync(r => r.CurrencyCode == currency && r.BaseCurrencyCode == baseCurrency);
            if (existing == null)
            {
                existing = new ExchangeRate { CurrencyCode = currency, BaseCurrencyCode = baseCurrency };
                _context.ExchangeRates.Add(existing);
            }

            existing.Rate = rate;
            existing.Source = source;
            existing.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            return ExchangeRateResult.Ok(existing);
        }

        public async Task<ConvertedCompanyTotals> GetConvertedTotalsAsync(IEnumerable<CompanyDetail> companies)
        {
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            var rates = await _context.ExchangeRates
                .AsNoTracking()
                .Where(r => r.BaseCurrencyCode == baseCurrency)
                .ToDictionaryAsync(r => r.CurrencyCode, r => r.Rate);

            var totals = new ConvertedCompanyTotals { BaseCurrencyCode = baseCurrency };
            decimal initial = 0, value = 0, dividends = 0;

            foreach (var company in companies)
            {
                var currency = CurrencyFormatter.Normalize(company.CurrencyCode);
                decimal factor;
                if (currency == baseCurrency)
                {
                    factor = 1m;
                }
                else if (rates.TryGetValue(currency, out var rate) && rate > 0)
                {
                    factor = rate;
                }
                else
                {
                    totals.MissingRateCompanies++;
                    continue;
                }

                initial += company.TotalInvestedInitial * factor;
                totals.InitialByCompanyId[company.Id] = company.TotalInvestedInitial * factor;
                value += company.TotalInvestedValue * factor;
                dividends += company.TotalDividends * factor;
                totals.Included.Add(company);
            }

            totals.InvestedInitial = Math.Round(initial, 2, MidpointRounding.AwayFromZero);
            totals.CurrentValue = Math.Round(value, 2, MidpointRounding.AwayFromZero);
            totals.Dividends = Math.Round(dividends, 2, MidpointRounding.AwayFromZero);
            return totals;
        }

        // ---------------------------------------------------------------- Tipos que faltan en operaciones (SPEC-01-09, RF-6)

        public async Task<int> CountMissingOperationRatesAsync() => (await LoadMissingRateOperationsAsync()).Count;

        public async Task<List<MissingOperationRate>> GetMissingOperationRatesAsync(CancellationToken cancellationToken = default)
        {
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            var operations = await LoadMissingRateOperationsAsync();
            var result = new List<MissingOperationRate>();

            foreach (var group in operations.GroupBy(o => o.EffectiveCurrencyCode))
            {
                // Una descarga por divisa hasta su operación más antigua
                var rates = await _currencyHistoryService.GetRatesAtAsync(group.Key, baseCurrency, group.Select(o => o.Date), cancellationToken);
                foreach (var operation in group)
                {
                    result.Add(new MissingOperationRate
                    {
                        OperationId = operation.Id,
                        Date = operation.Date,
                        CompanyName = operation.CompanyName,
                        Type = operation.Type,
                        Amount = operation.Amount,
                        CurrencyCode = group.Key,
                        BaseCurrencyCode = baseCurrency,
                        ProposedRate = rates.TryGetValue(operation.Date.Date, out var rate) ? Math.Round(rate, 6, MidpointRounding.AwayFromZero) : null
                    });
                }
            }

            return result.OrderBy(r => r.Date).ThenBy(r => r.CompanyName).ToList();
        }

        public async Task<int> SaveOperationRatesAsync(IReadOnlyDictionary<int, decimal> ratesByOperationId)
        {
            var valid = ratesByOperationId.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
            if (valid.Count == 0)
            {
                return 0;
            }

            var baseCurrency = await GetBaseCurrencyCodeAsync();
            var ids = valid.Keys.ToList();

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var operations = await _context.Operations
                    .Where(o => ids.Contains(o.Id) && o.ExchangeRate == null)
                    .ToListAsync();

                var saved = 0;
                foreach (var operation in operations)
                {
                    // Solo operaciones en otra divisa: una de la base nunca lleva tipo
                    if (operation.EffectiveCurrencyCode == baseCurrency)
                    {
                        continue;
                    }

                    operation.ExchangeRate = Math.Round(valid[operation.Id], 6, MidpointRounding.AwayFromZero);
                    operation.ExchangeRateTo = baseCurrency;
                    saved++;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return saved;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        /// <summary>Operaciones en una divisa distinta de la base y sin tipo guardado (sin seguimiento)</summary>
        private async Task<List<Operation>> LoadMissingRateOperationsAsync()
        {
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            var operations = await _context.Operations
                .AsNoTracking()
                .Where(o => o.ExchangeRate == null && o.CurrencyCode != null)
                .ToListAsync();

            return operations.Where(o => o.EffectiveCurrencyCode != baseCurrency).ToList();
        }

        public async Task<ConvertedSaleTotals> GetConvertedSaleTotalsAsync(IEnumerable<SaleHistory> sales, IReadOnlyDictionary<int, string> currencyByCompany)
        {
            var converted = await GetConvertedSalesAsync(sales, currencyByCompany);
            var totals = new ConvertedSaleTotals { BaseCurrencyCode = await GetBaseCurrencyCodeAsync() };
            decimal amount = 0, commission = 0, profit = 0, cost = 0;

            foreach (var sale in converted)
            {
                if (sale.MissingRate)
                {
                    totals.MissingRateSales++;
                    continue;
                }

                amount += sale.Amount;
                commission += sale.Commission;
                profit += sale.Profit;
                cost += sale.Cost;

                if (!sale.IsForeign)
                {
                    continue;
                }

                if (sale.Approximate)
                {
                    totals.ApproximateSales++;
                }
                else
                {
                    totals.ConvertedSales++;
                }
            }

            totals.Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
            totals.Commission = Math.Round(commission, 2, MidpointRounding.AwayFromZero);
            totals.Profit = Math.Round(profit, 2, MidpointRounding.AwayFromZero);
            totals.Cost = Math.Round(cost, 2, MidpointRounding.AwayFromZero);
            // Rentabilidad media ponderada por lo invertido (SPEC-02-05, cambio 08/12/2026), con las sumas sin redondear
            totals.WeightedReturnPercent = cost > 0 ? Math.Round(profit / cost * 100m, 2, MidpointRounding.AwayFromZero) : null;
            return totals;
        }

        public async Task<List<ConvertedSale>> GetConvertedSalesAsync(IEnumerable<SaleHistory> sales, IReadOnlyDictionary<int, string> currencyByCompany)
        {
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            var currentRates = await _context.ExchangeRates
                .AsNoTracking()
                .Where(r => r.BaseCurrencyCode == baseCurrency)
                .ToDictionaryAsync(r => r.CurrencyCode, r => r.Rate);

            var salesList = sales.ToList();

            // SPEC-02-05 (RF-10): cada venta y cada compra cerrada se convierten con su tipo guardado.
            // SPEC-01-11: hacen falta la Venta (su comisión) y las compras cerradas (sus lotes) de todas las ventas.
            var saleIds = salesList.Select(s => s.Id).ToList();
            var operationIds = salesList.Select(s => s.OperationId).ToList();

            var saleOperations = saleIds.Count == 0
                ? new Dictionary<int, Operation>()
                : (await _context.Operations
                    .AsNoTracking()
                    .Where(o => operationIds.Contains(o.Id))
                    .ToListAsync())
                    .ToDictionary(o => o.Id);
            var closedLots = saleIds.Count == 0
                ? new Dictionary<int, List<Operation>>()
                : (await _context.Operations
                    .AsNoTracking()
                    .Where(o => o.SaleHistoryId != null && saleIds.Contains(o.SaleHistoryId.Value))
                    .ToListAsync())
                    .GroupBy(o => o.SaleHistoryId!.Value)
                    .ToDictionary(g => g.Key, g => g.ToList());

            var result = new List<ConvertedSale>();
            foreach (var sale in salesList)
            {
                var currency = CurrencyOf(sale, currencyByCompany);
                saleOperations.TryGetValue(sale.OperationId, out var saleOperation);
                closedLots.TryGetValue(sale.Id, out var lots);
                lots ??= new List<Operation>();

                // En la divisa de la empresa: cobrado neto − coste = beneficio guardado
                var saleCommission = saleOperation?.Commission ?? sale.Commission;
                var converted = new ConvertedSale
                {
                    SaleHistoryId = sale.Id,
                    CompanyId = sale.CompanyId,
                    CompanyName = sale.CompanyName,
                    SaleDate = sale.SaleDate,
                    Shares = sale.NumberOfShares,
                    IsForeign = currency != baseCurrency,
                    NetProceedsOriginal = sale.Amount - saleCommission
                };
                converted.CostOriginal = converted.NetProceedsOriginal - sale.Profit;
                result.Add(converted);

                if (!converted.IsForeign)
                {
                    converted.Amount = sale.Amount;
                    converted.Commission = sale.Commission;
                    converted.NetProceeds = converted.NetProceedsOriginal;
                    converted.Cost = converted.CostOriginal;
                    converted.Lots = lots.Select(lot => new ConvertedSaleLot
                    {
                        OperationId = lot.Id,
                        Date = lot.Date,
                        Shares = lot.NumberOfShares,
                        CostOriginal = LotCost(lot),
                        Cost = LotCost(lot)
                    }).ToList();
                    continue;
                }

                // Tipo de la Venta: el guardado en la operación; si no vale, el actual
                var saleRate = StoredRate(saleOperation, baseCurrency);
                if (saleRate == null)
                {
                    saleRate = CurrentRate(currentRates, currency);
                    converted.Approximate = true;
                }
                if (saleRate == null)
                {
                    converted.MissingRate = true;
                    continue;
                }

                // Coste y comisiones de las compras cerradas, cada una con su tipo
                decimal cost = 0, buyCommission = 0;
                var missingBuyRate = false;
                if (lots.Count > 0)
                {
                    foreach (var lot in lots)
                    {
                        var buyRate = StoredRate(lot, baseCurrency);
                        if (buyRate == null)
                        {
                            buyRate = CurrentRate(currentRates, currency);
                            converted.Approximate = true;
                        }
                        if (buyRate == null)
                        {
                            missingBuyRate = true;
                            break;
                        }

                        cost += lot.PricePerShare * lot.NumberOfShares * buyRate.Value;
                        buyCommission += lot.Commission * buyRate.Value;
                        converted.Lots.Add(new ConvertedSaleLot
                        {
                            OperationId = lot.Id,
                            Date = lot.Date,
                            Shares = lot.NumberOfShares,
                            CostOriginal = LotCost(lot),
                            Cost = LotCost(lot) * buyRate.Value
                        });
                    }
                }
                else
                {
                    // Venta anterior a SPEC-02-03: sin compras enlazadas se usa el coste medio con el tipo actual
                    var currentRate = CurrentRate(currentRates, currency);
                    if (currentRate == null)
                    {
                        missingBuyRate = true;
                    }
                    else
                    {
                        cost = sale.AverageBuyPrice * sale.NumberOfShares * currentRate.Value;
                        buyCommission = Math.Max(sale.Commission - (saleOperation?.Commission ?? 0m), 0m) * currentRate.Value;
                        converted.Approximate = true;
                    }
                }

                if (missingBuyRate)
                {
                    converted.MissingRate = true;
                    converted.Lots.Clear();
                    continue;
                }

                converted.Amount = sale.Amount * saleRate.Value;
                converted.Commission = saleCommission * saleRate.Value + buyCommission;
                converted.NetProceeds = converted.Amount - saleCommission * saleRate.Value;
                converted.Cost = cost + buyCommission;
            }

            return result;
        }

        /// <summary>Coste de una compra cerrada en su divisa: precio × acciones + comisión</summary>
        private static decimal LotCost(Operation lot) => lot.PricePerShare * lot.NumberOfShares + lot.Commission;

        private static string CurrencyOf(SaleHistory sale, IReadOnlyDictionary<int, string> currencyByCompany) =>
            CurrencyFormatter.Normalize(sale.CompanyId.HasValue && currencyByCompany.TryGetValue(sale.CompanyId.Value, out var code) ? code : null);

        /// <summary>Tipo guardado en la operación; solo vale si es mayor que 0 y su destino es la divisa base actual</summary>
        private static decimal? StoredRate(Operation? operation, string baseCurrency) =>
            operation?.ExchangeRate is > 0
                && string.Equals(operation.ExchangeRateTo, baseCurrency, StringComparison.OrdinalIgnoreCase)
                ? operation.ExchangeRate
                : null;

        private static decimal? CurrentRate(IReadOnlyDictionary<string, decimal> rates, string currency) =>
            rates.TryGetValue(currency, out var rate) && rate > 0 ? rate : null;

        private static string RateText(string from, string to, decimal rate) =>
            $"1 {from} = {rate.ToString("0.######", CultureInfo.CurrentCulture)} {to}";

        private static string CurrentRateNote(ExchangeRate rate) =>
            $"Tipo actual de Configuración ({rate.SourceLabel}, {rate.UpdatedAt:dd/MM/yyyy HH:mm}).";

        private async Task<string> GetCompanyCurrencyAsync(int? companyId)
        {
            var countryCode = await _context.CompanyDetails
                .AsNoTracking()
                .Where(c => c.Id == companyId)
                .Select(c => c.CountryCode)
                .FirstOrDefaultAsync();
            if (string.IsNullOrWhiteSpace(countryCode))
            {
                return CurrencyFormatter.DefaultCurrency;
            }

            var currency = await _context.Countries
                .AsNoTracking()
                .Where(c => c.Code == countryCode)
                .Select(c => c.CurrencyCode)
                .FirstOrDefaultAsync();
            return CurrencyFormatter.Normalize(currency);
        }

        /// <summary>
        /// Rellena el tipo, su destino y la nota de procedencia: el guardado en la operación
        /// o, si no tiene, el actual.
        /// </summary>
        private async Task<decimal?> ApplyRateAsync(ExchangeDetails details, string currency, decimal? storedRate, string? storedTo)
        {
            details.OriginalCurrencyCode = currency;

            // Divisa base: no hay nada que convertir
            var baseCurrency = await GetBaseCurrencyCodeAsync();
            if (currency == baseCurrency)
            {
                details.IsBaseCurrency = true;
                details.TargetCurrencyCode = baseCurrency;
                details.HasRate = false;
                return null;
            }

            if (storedRate.HasValue && storedRate.Value > 0 && !string.IsNullOrWhiteSpace(storedTo))
            {
                details.TargetCurrencyCode = CurrencyFormatter.Normalize(storedTo);
                details.HasRate = true;
                details.RateText = RateText(currency, details.TargetCurrencyCode, storedRate.Value);
                details.RateNote = "Tipo guardado en la operación.";
                return storedRate.Value;
            }

            var current = await GetCurrentRateAsync(currency);
            if (current != null)
            {
                details.TargetCurrencyCode = current.BaseCurrencyCode;
                details.HasRate = true;
                details.RateText = RateText(currency, current.BaseCurrencyCode, current.Rate);
                details.RateNote = "Sin tipo guardado en la operación: se usa el tipo actual, así que el resultado es orientativo. " + CurrentRateNote(current);
                return current.Rate;
            }

            details.TargetCurrencyCode = await GetBaseCurrencyCodeAsync();
            details.HasRate = false;
            details.RateText = null;
            details.RateNote = "Sin tipo de cambio: ni la operación ni Configuración tienen uno para esta divisa.";
            return null;
        }

        private static ExchangeDetailLine Line(string label, decimal amount, ExchangeDetails details, decimal? rate) => new()
        {
            Label = label,
            Original = CurrencyFormatter.Format(amount, details.OriginalCurrencyCode),
            Converted = details.HasRate && rate.HasValue
                ? CurrencyFormatter.Format(Convert(amount, rate.Value), details.TargetCurrencyCode)
                : null
        };

        public async Task<ExchangeDetails> GetOperationDetailsAsync(Operation operation)
        {
            var details = new ExchangeDetails
            {
                Title = $"{operation.Type} · {operation.CompanyName}",
                Subtitle = $"Fecha: {operation.Date:dd/MM/yyyy}"
            };
            var rate = await ApplyRateAsync(details, operation.EffectiveCurrencyCode, operation.ExchangeRate, operation.ExchangeRateTo);
            details.Lines.Add(Line("Importe", operation.Amount, details, rate));
            details.Lines.Add(Line("Comisión", operation.Commission, details, rate));
            return details;
        }

        public async Task<ExchangeDetails> GetSaleDetailsAsync(SaleHistory sale)
        {
            var details = new ExchangeDetails
            {
                Title = $"Venta · {sale.CompanyName}",
                Subtitle = $"Fecha: {sale.SaleDate:dd/MM/yyyy}"
            };

            var currency = await GetCompanyCurrencyAsync(sale.CompanyId);
            var saleOperation = await _context.Operations
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == sale.OperationId);
            var rate = await ApplyRateAsync(details, currency, saleOperation?.ExchangeRate, saleOperation?.ExchangeRateTo);
            details.Lines.Add(Line("Importe", sale.Amount, details, rate));
            details.Lines.Add(Line("Comisión", sale.Commission, details, rate));
            details.Lines.Add(Line("Beneficio", sale.Profit, details, rate));
            return details;
        }

        public async Task<ExchangeDetails> GetCompanyDetailsAsync(CompanyDetail company)
        {
            var details = new ExchangeDetails
            {
                Title = company.Name,
                Subtitle = string.IsNullOrWhiteSpace(company.Ticker) ? null : $"Ticker: {company.Ticker}"
            };
            // Las empresas siempre se convierten con el tipo actual
            var rate = await ApplyRateAsync(details, CurrencyFormatter.Normalize(company.CurrencyCode), null, null);
            if (details.HasRate)
            {
                details.RateNote = CurrentRateNote((await GetCurrentRateAsync(company.CurrencyCode))!);
            }
            details.Lines.Add(Line("Total invertido", company.TotalInvestedInitial, details, rate));
            details.Lines.Add(Line("Valor actual", company.TotalInvestedValue, details, rate));
            details.Lines.Add(Line("Dividendos", company.TotalDividends, details, rate));
            return details;
        }
    }
}
