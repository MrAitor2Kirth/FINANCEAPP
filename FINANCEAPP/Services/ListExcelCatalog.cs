using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>Una columna del fichero de una lista</summary>
    public class ExcelColumn
    {
        public const string CalculatedSuffix = " (calc.)";

        public required string Header { get; init; }

        public ExcelValueType Type { get; init; }

        /// <summary>Se exporta para consulta y se ignora al importar</summary>
        public bool IsCalculated { get; init; }

        /// <summary>Literales admitidos en una fila nueva (exactos); null = cualquiera</summary>
        public IReadOnlyList<string>? AllowedValues { get; init; }

        public required Func<object, ExcelExportContext, object?> GetValue { get; init; }
    }

    /// <summary>Descripción de una lista: exportar e importar usan la misma, así que el fichero no puede divergir</summary>
    public class ExcelListDefinition
    {
        public required ExcelListKind Kind { get; init; }

        /// <summary>Base del nombre del fichero y nombre de la hoja</summary>
        public required string FileName { get; init; }

        public bool CanImport { get; init; } = true;

        /// <summary>Columna del elemento padre en las sublistas</summary>
        public string? ParentColumn { get; init; }

        public required IReadOnlyList<ExcelColumn> Columns { get; init; }

        /// <summary>Segunda hoja del fichero (SPEC-22-02, RF-9): su nombre es el de <see cref="FileName"/> de esta definición</summary>
        public ExcelListDefinition? SecondarySheet { get; init; }

        /// <summary>Filas de la segunda hoja que salen de cada fila de la primera</summary>
        public Func<object, IEnumerable<object>>? SecondaryRows { get; init; }

        public ExcelColumn? FindColumn(string header) => Columns.FirstOrDefault(c => c.Header == header);
    }

    /// <summary>
    /// Definición de las 19 listas (SPEC-20-03 y SPEC-22-02). Una lista nueva se da de alta aquí.
    /// </summary>
    public static class ListExcelCatalog
    {
        private static readonly string[] OperationTypes = { "Compra", "Venta", "Dividendo", "Traspaso" };
        private static readonly string[] FundOperationTypes = { "Aportación", "Reembolso", "Traspaso Entrada", "Traspaso Salida" };
        private static readonly string[] FundTypes = { "Renta Variable", "Renta Fija", "Mixto", "Monetario", "Índice", "Temático" };
        private static readonly string[] BankAccountTypes = { "Corriente", "Ahorro", "Depósito", "Cuenta Remunerada" };
        private static readonly string[] BankOperationTypes = { "Ingreso", "Gasto", "Intereses", "Comisiones", "Traspaso Entrada", "Traspaso Salida" };
        private static readonly string[] SafeHavenTypes = { "Oro", "Plata", "Platino", "Paladio", "Bitcoin", "Ethereum", "Criptomonedas Otras", "Bonos del Tesoro" };
        private static readonly string[] SafeHavenOperationTypes = { "Compra", "Venta" };
        private static readonly string[] PropertyTypes = { "Apartamento", "Casa", "Duplex", "Local Comercial", "Oficina", "Garaje", "Terreno" };
        private static readonly string[] PropertyStatuses = { "Alquilado", "Vacío", "Uso Propio", "En Venta", "Vendida" };
        private static readonly string[] PropertyCategories = { "Ingreso", "Gasto" };
        private static readonly string[] DividendStatuses = { DividendPaymentRules.StatusPending, DividendPaymentRules.StatusCollected };

        public const string BudgetYes = "Sí";
        public const string BudgetNo = "No";
        private static readonly string[] BudgetYesNo = { BudgetYes, BudgetNo };

        public const string MarkActive = "Activa";
        public const string MarkInactive = "Inactiva";
        private static readonly string[] MarkStates = { MarkActive, MarkInactive };

        public static readonly IReadOnlyDictionary<string, string[]> PropertyTypesByCategory = new Dictionary<string, string[]>
        {
            ["Ingreso"] = new[] { "Alquiler", "Venta" },
            ["Gasto"] = new[] { "IBI", "Comunidad", "Reforma", "Seguro", "Hipoteca", "Servicios" }
        };

        private static readonly Dictionary<ExcelListKind, ExcelListDefinition> Definitions = BuildDefinitions();

        public static ExcelListDefinition Get(ExcelListKind kind) => Definitions[kind];

        private static ExcelColumn Text<T>(string header, Func<T, object?> read, IReadOnlyList<string>? allowed = null) =>
            Column(header, ExcelValueType.Text, read, allowed: allowed);

        private static ExcelColumn Number<T>(string header, Func<T, object?> read) => Column(header, ExcelValueType.Number, read);

        private static ExcelColumn Date<T>(string header, Func<T, object?> read) => Column(header, ExcelValueType.Date, read);

        private static ExcelColumn Column<T>(string header, ExcelValueType type, Func<T, object?> read, IReadOnlyList<string>? allowed = null) => new()
        {
            Header = header,
            Type = type,
            AllowedValues = allowed,
            GetValue = (row, _) => read((T)row)
        };

        private static ExcelColumn Calc<T>(string header, ExcelValueType type, Func<T, object?> read) => new()
        {
            Header = header + ExcelColumn.CalculatedSuffix,
            Type = type,
            IsCalculated = true,
            GetValue = (row, _) => read((T)row)
        };

        private static ExcelColumn CalcWith<T>(string header, ExcelValueType type, Func<T, ExcelExportContext, object?> read) => new()
        {
            Header = header + ExcelColumn.CalculatedSuffix,
            Type = type,
            IsCalculated = true,
            GetValue = (row, context) => read((T)row, context)
        };

        private static ExcelColumn CompanyData(string header, ExcelValueType type, Func<CompanyDetail, object?> read) => new()
        {
            Header = header,
            Type = type,
            GetValue = (row, context) => read(RealCompany((CompanyDetail)row, context))
        };

        private static CompanyDetail RealCompany(CompanyDetail row, ExcelExportContext context) =>
            CompanyExtra(row, context)?.Real ?? row;

        private static CompanyExcelExtra? CompanyExtra(CompanyDetail row, ExcelExportContext context) =>
            context.Extra.TryGetValue(row.Id, out var extra) ? extra as CompanyExcelExtra : null;

        private static string? TickerOf(int? companyId, ExcelExportContext context) =>
            companyId.HasValue && context.Tickers.TryGetValue(companyId.Value, out var ticker) ? ticker : null;

        private static Dictionary<ExcelListKind, ExcelListDefinition> BuildDefinitions()
        {
            var definitions = new[]
            {
                new ExcelListDefinition
                {
                    // Dos hojas (SPEC-22-02, RF-9): «presupuestos» con las cabeceras y «lineas» con sus líneas
                    Kind = ExcelListKind.Budgets,
                    FileName = "presupuestos",
                    Columns = new[]
                    {
                        Column<Budget>("Id", ExcelValueType.Integer, b => b.Id > 0 ? (int?)b.Id : null),
                        Column<Budget>("Año", ExcelValueType.Integer, b => b.Year),
                        Text<Budget>("Descripción", b => b.Description),
                        Calc<Budget>("Vigente", ExcelValueType.Text, b => b.IsCurrent ? BudgetYes : BudgetNo),
                        Calc<Budget>("Nº de líneas", ExcelValueType.Integer, b => b.Lines.Count)
                    },
                    SecondaryRows = budget => ((Budget)budget).Lines,
                    SecondarySheet = new ExcelListDefinition
                    {
                        Kind = ExcelListKind.Budgets,
                        FileName = "lineas",
                        Columns = new[]
                        {
                            Column<BudgetLine>("Id", ExcelValueType.Integer, l => l.Id > 0 ? (int?)l.Id : null),
                            Column<BudgetLine>("Presupuesto (Id)", ExcelValueType.Integer, l => l.BudgetId > 0 ? (int?)l.BudgetId : null),
                            Text<BudgetLine>("Naturaleza", l => l.Kind, BudgetRules.Kinds),
                            Text<BudgetLine>("Descripción", l => l.Description),
                            Number<BudgetLine>("Precio", l => l.Amount),
                            Text<BudgetLine>("Periodicidad", l => l.Periodicity, BudgetRules.Periodicities),
                            Text<BudgetLine>("Generar movimientos", l => l.GenerateMovements ? BudgetYes : BudgetNo, BudgetYesNo),
                            Text<BudgetLine>("Fecha de generación", l => l.GenerationTiming, BudgetRules.Timings),
                            Column<BudgetLine>("Día", ExcelValueType.Integer, l => l.Day),
                            Column<BudgetLine>("Mes", ExcelValueType.Integer, l => l.Month),
                            Date<BudgetLine>("Desde", l => l.DateFrom),
                            Date<BudgetLine>("Hasta", l => l.DateTo),
                            Text<BudgetLine>("Cuenta bancaria", l => l.BankAccountName),
                            Text<BudgetLine>("Estatus", l => l.Status, BudgetRules.Statuses),
                            Text<BudgetLine>("Tipo", l => l.CostType, BudgetRules.CostTypes),
                            Text<BudgetLine>("Categoría", l => l.Category, BudgetRules.Categories),
                            Text<BudgetLine>("Notas", l => l.Notes),
                            Calc<BudgetLine>("Equivalente mensual", ExcelValueType.Number, l => BudgetSummary.MonthlyEquivalent(l)),
                            Calc<BudgetLine>("Equivalente anual", ExcelValueType.Number, l => BudgetSummary.MonthlyEquivalent(l) * 12)
                        }
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.Companies,
                    FileName = "empresas",
                    Columns = new[]
                    {
                        CompanyData("Nombre", ExcelValueType.Text, c => c.Name),
                        CompanyData("Ticker", ExcelValueType.Text, c => c.Ticker),
                        CompanyData("Sector", ExcelValueType.Text, c => c.Sector),
                        CompanyData("País", ExcelValueType.Text, c => c.CountryCode),
                        CompanyData("Precio actual", ExcelValueType.Number, c => c.CurrentPrice),
                        CompanyData("Dividend yield (%)", ExcelValueType.Number, c => c.DividendYield),
                        CompanyData("Próxima fecha de dividendo", ExcelValueType.Date, c => c.NextDividendDate),
                        Calc<CompanyDetail>("Divisa", ExcelValueType.Text, c => c.CurrencyCode),
                        Calc<CompanyDetail>("Precio en vivo", ExcelValueType.Number, c => c.LivePrice),
                        Calc<CompanyDetail>("Inversión", ExcelValueType.Number, c => c.TotalInvestedInitial),
                        Calc<CompanyDetail>("Nº acciones", ExcelValueType.Number, c => c.NumberOfShares),
                        Calc<CompanyDetail>("Dividendos", ExcelValueType.Number, c => c.TotalDividends),
                        Calc<CompanyDetail>("Valor", ExcelValueType.Number, c => c.TotalInvestedValue),
                        CalcWith<CompanyDetail>("Rentabilidad %", ExcelValueType.Number, (c, x) => CompanyExtra(c, x)?.PriceReturn),
                        CalcWith<CompanyDetail>("Rentabilidad con dividendos %", ExcelValueType.Number, (c, x) => CompanyExtra(c, x)?.DividendReturn),
                        CalcWith<CompanyDetail>("Peso %", ExcelValueType.Number, (c, x) => CompanyExtra(c, x)?.WeightPercent)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.Operations,
                    FileName = "operaciones",
                    Columns = new[]
                    {
                        Column<Operation>("Id", ExcelValueType.Integer, o => o.Id),
                        Text<Operation>("Empresa", o => o.CompanyName),
                        Text<Operation>("Tipo", o => o.Type, OperationTypes),
                        Date<Operation>("Fecha apertura", o => o.Date),
                        Date<Operation>("Fecha cierre", o => o.CloseDate),
                        Number<Operation>("Precio/Acción", o => o.PricePerShare),
                        Number<Operation>("Nº acciones", o => o.NumberOfShares),
                        Number<Operation>("Comisiones", o => o.Commission),
                        Number<Operation>("Importe", o => o.Amount),
                        Number<Operation>("Tipo de cambio", o => o.ExchangeRate),
                        Calc<Operation>("Divisa", ExcelValueType.Text, o => o.EffectiveCurrencyCode),
                        Calc<Operation>("Estado", ExcelValueType.Text, o => o.Status)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.Dividends,
                    FileName = "dividendos",
                    Columns = new[]
                    {
                        Text<DividendPayment>("Empresa", d => d.CompanyName),
                        new ExcelColumn { Header = "Ticker", Type = ExcelValueType.Text, GetValue = (row, context) => TickerOf(((DividendPayment)row).CompanyId, context) },
                        Date<DividendPayment>("Fecha de pago", d => d.PaymentDate),
                        Date<DividendPayment>("Ex-dividendo", d => d.ExDividendDate),
                        Number<DividendPayment>("Importe por acción", d => d.AmountPerShare),
                        Number<DividendPayment>("Nº acciones", d => d.NumberOfShares),
                        Number<DividendPayment>("% dividendo", d => d.DividendPercent),
                        Text<DividendPayment>("Estado", d => d.Status, DividendStatuses),
                        Text<DividendPayment>("Notas", d => d.Notes),
                        Calc<DividendPayment>("Importe total", ExcelValueType.Number, d => d.TotalAmount),
                        Calc<DividendPayment>("Divisa", ExcelValueType.Text, d => d.CurrencyCode),
                        Calc<DividendPayment>("Origen", ExcelValueType.Text, d => d.Source)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.ChartMarks,
                    FileName = "marcas",
                    Columns = new[]
                    {
                        Date<ChartMarkListItem>("Fecha", m => m.Date),
                        Text<ChartMarkListItem>("Empresa", m => m.CompanyName),
                        new ExcelColumn { Header = "Ticker", Type = ExcelValueType.Text, GetValue = (row, context) => TickerOf(((ChartMarkListItem)row).CompanyId, context) },
                        Text<ChartMarkListItem>("Descripción", m => m.Description),
                        Text<ChartMarkListItem>("Estado", m => m.IsActive ? MarkActive : MarkInactive, MarkStates)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.BenchmarkIndices,
                    FileName = "indices",
                    Columns = new[]
                    {
                        Text<BenchmarkIndexSummary>("Nombre", i => i.Name),
                        Text<BenchmarkIndexSummary>("Símbolo", i => i.Symbol),
                        Calc<BenchmarkIndexSummary>("Último cierre", ExcelValueType.Number, i => i.LastClose),
                        Calc<BenchmarkIndexSummary>("Fecha último cierre", ExcelValueType.Date, i => i.LastDate)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.Countries,
                    FileName = "paises",
                    Columns = new[]
                    {
                        Text<Country>("Código", c => c.Code),
                        Text<Country>("Nombre", c => c.Name),
                        Text<Country>("Región", c => c.Region),
                        Text<Country>("Divisa", c => c.CurrencyCode)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.Funds,
                    FileName = "fondos",
                    Columns = new[]
                    {
                        Text<Fund>("Nombre", f => f.Name),
                        Text<Fund>("Tipo", f => f.FundType, FundTypes),
                        Text<Fund>("Gestor", f => f.Manager),
                        Text<Fund>("ISIN", f => f.ISIN),
                        Number<Fund>("TER (%)", f => f.TER),
                        Number<Fund>("Rentabilidad histórica (%)", f => f.HistoricalReturn),
                        Number<Fund>("Total invertido", f => f.TotalInvested),
                        Number<Fund>("Valor actual", f => f.CurrentValue),
                        Calc<Fund>("Rentabilidad %", ExcelValueType.Number, f => f.CurrentReturn)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.FundOperations,
                    FileName = "operaciones-fondo",
                    ParentColumn = "Fondo",
                    Columns = new[]
                    {
                        Text<FundOperation>("Fondo", o => o.FundName),
                        Text<FundOperation>("Tipo", o => o.Type, FundOperationTypes),
                        Number<FundOperation>("Importe", o => o.Amount),
                        Date<FundOperation>("Fecha", o => o.Date)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.FundValues,
                    FileName = "valores-fondo",
                    ParentColumn = "Fondo",
                    Columns = new[]
                    {
                        Text<FundValueHistory>("Fondo", v => v.FundName),
                        Date<FundValueHistory>("Fecha", v => v.Date),
                        Number<FundValueHistory>("Valor", v => v.Value),
                        Text<FundValueHistory>("Notas", v => v.Notes),
                        Calc<FundValueHistory>("Rentabilidad %", ExcelValueType.Number, v => v.ReturnAtDate)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.BankAccounts,
                    FileName = "cuentas",
                    Columns = new[]
                    {
                        Text<BankAccount>("Nombre", a => a.Name),
                        Text<BankAccount>("Banco", a => a.BankName),
                        Text<BankAccount>("IBAN", a => a.IBAN),
                        Text<BankAccount>("Tipo", a => a.AccountType, BankAccountTypes),
                        Number<BankAccount>("Saldo inicial", a => a.OpeningBalance),
                        Calc<BankAccount>("Saldo actual", ExcelValueType.Number, a => a.CurrentBalance)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.BankOperations,
                    FileName = "movimientos",
                    ParentColumn = "Cuenta",
                    Columns = new[]
                    {
                        Text<BankOperation>("Cuenta", o => o.AccountName),
                        Text<BankOperation>("Tipo", o => o.Type, BankOperationTypes),
                        Number<BankOperation>("Importe", o => o.Amount),
                        Date<BankOperation>("Fecha", o => o.Date),
                        Text<BankOperation>("Descripción", o => o.Description)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.SafeHavenAssets,
                    FileName = "activos-refugio",
                    Columns = new[]
                    {
                        Text<SafeHavenAsset>("Nombre", a => a.Name),
                        Text<SafeHavenAsset>("Tipo de activo", a => a.AssetType, SafeHavenTypes),
                        Number<SafeHavenAsset>("Valor actual", a => a.CurrentValue),
                        Calc<SafeHavenAsset>("Total invertido", ExcelValueType.Number, a => a.TotalInvested),
                        CalcWith<SafeHavenAsset>("% del total", ExcelValueType.Number, SafeHavenShare)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.SafeHavenOperations,
                    FileName = "operaciones-refugio",
                    ParentColumn = "Activo",
                    Columns = new[]
                    {
                        Text<SafeHavenOperation>("Activo", o => o.AssetName),
                        Text<SafeHavenOperation>("Tipo", o => o.Type, SafeHavenOperationTypes),
                        Number<SafeHavenOperation>("Importe", o => o.Amount),
                        Date<SafeHavenOperation>("Fecha", o => o.Date)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.Properties,
                    FileName = "inmuebles",
                    Columns = new[]
                    {
                        Text<Property>("Nombre", p => p.Name),
                        Text<Property>("Tipo", p => p.PropertyType, PropertyTypes),
                        Text<Property>("Dirección", p => p.Address),
                        Number<Property>("Precio compra", p => p.PurchasePrice),
                        Date<Property>("Fecha compra", p => p.PurchaseDate),
                        Number<Property>("Valor actual", p => p.CurrentValue),
                        Text<Property>("Estado", p => p.Status, PropertyStatuses),
                        Number<Property>("Renta mensual", p => p.MonthlyRent),
                        Calc<Property>("Fecha venta", ExcelValueType.Date, p => p.SaleDate),
                        Calc<Property>("Total invertido", ExcelValueType.Number, p => p.TotalInvested),
                        Calc<Property>("Ingresos", ExcelValueType.Number, p => p.TotalIncome),
                        Calc<Property>("Resultado", ExcelValueType.Number, p => p.NetResult)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.PropertyOperations,
                    FileName = "operaciones-inmueble",
                    ParentColumn = "Inmueble",
                    Columns = new[]
                    {
                        Text<PropertyOperation>("Inmueble", o => o.PropertyName),
                        Text<PropertyOperation>("Categoría", o => o.Category, PropertyCategories),
                        Text<PropertyOperation>("Tipo", o => o.Type),
                        Number<PropertyOperation>("Importe", o => o.Amount),
                        Date<PropertyOperation>("Fecha", o => o.Date),
                        Text<PropertyOperation>("Descripción", o => o.Description)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.SalesHistory,
                    FileName = "historico-ventas",
                    CanImport = false,
                    Columns = new[]
                    {
                        Column<SaleHistory>("Nº", ExcelValueType.Integer, s => s.Id),
                        Text<SaleHistory>("Empresa", s => s.CompanyName),
                        Text<SaleHistory>("Ticker", s => s.Ticker),
                        Date<SaleHistory>("Fecha venta", s => s.SaleDate),
                        Number<SaleHistory>("Nº acciones", s => s.NumberOfShares),
                        Number<SaleHistory>("Precio medio compra", s => s.AverageBuyPrice),
                        Number<SaleHistory>("Precio venta", s => s.SellPrice),
                        Number<SaleHistory>("Importe", s => s.Amount),
                        Number<SaleHistory>("Comisiones", s => s.Commission),
                        Number<SaleHistory>("Beneficio", s => s.Profit),
                        Number<SaleHistory>("Rentabilidad %", s => s.ReturnPercent),
                        new ExcelColumn
                        {
                            Header = "Banco",
                            Type = ExcelValueType.Text,
                            GetValue = (row, context) => context.Extra.TryGetValue(((SaleHistory)row).Id, out var bank) ? bank : null
                        }
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.WealthSnapshots,
                    FileName = "patrimonio",
                    CanImport = false,
                    Columns = new[]
                    {
                        Text<WealthSnapshotRow>("Periodo", r => $"{r.Snapshot.Year:0000}-{r.Snapshot.Month:00}"),
                        Column<WealthSnapshotRow>("Fecha de captura", ExcelValueType.DateTime, r => r.Snapshot.CapturedAt),
                        Text<WealthSnapshotRow>("Divisa", r => r.Snapshot.CurrencyCode),
                        Number<WealthSnapshotRow>("Total", r => r.Snapshot.TotalPatrimony),
                        Number<WealthSnapshotRow>("Total invertido", r => r.Snapshot.TotalInvested),
                        Number<WealthSnapshotRow>("Plusvalía latente", r => r.Snapshot.LatentGain),
                        Number<WealthSnapshotRow>("Acciones", r => r.Snapshot.StocksValue),
                        Number<WealthSnapshotRow>("Acciones invertido", r => r.Snapshot.StocksInvested),
                        Number<WealthSnapshotRow>("Fondos", r => r.Snapshot.FundsValue),
                        Number<WealthSnapshotRow>("Fondos invertido", r => r.Snapshot.FundsInvested),
                        Number<WealthSnapshotRow>("Banco", r => r.Snapshot.BankBalance),
                        Number<WealthSnapshotRow>("Refugio", r => r.Snapshot.SafeHavenValue),
                        Number<WealthSnapshotRow>("Refugio invertido", r => r.Snapshot.SafeHavenInvested),
                        Number<WealthSnapshotRow>("Inmuebles", r => r.Snapshot.RealEstateValue),
                        Number<WealthSnapshotRow>("Inmuebles invertido", r => r.Snapshot.RealEstateInvested),
                        Number<WealthSnapshotRow>("Variación", r => r.VsPrevious?.Amount),
                        Number<WealthSnapshotRow>("Variación %", r => r.VsPrevious?.Percent),
                        Text<WealthSnapshotRow>("Nota", r => r.Snapshot.Note)
                    }
                },
                new ExcelListDefinition
                {
                    Kind = ExcelListKind.MarketCatalog,
                    FileName = "catalogo-mercado",
                    CanImport = false,
                    Columns = new[]
                    {
                        Text<MarketCompany>("Ticker", c => c.Ticker),
                        Text<MarketCompany>("Nombre", c => c.Name),
                        Text<MarketCompany>("País", c => c.CountryCode),
                        Text<MarketCompany>("Índices", c => c.Indices)
                    }
                }
            };

            return definitions.ToDictionary(d => d.Kind);
        }

        private static object? SafeHavenShare(SafeHavenAsset asset, ExcelExportContext context)
        {
            var total = context.Rows.OfType<SafeHavenAsset>().Sum(a => a.TotalInvested);
            return total > 0 ? Math.Round(asset.TotalInvested / total * 100, 2) : 0m;
        }
    }
}
