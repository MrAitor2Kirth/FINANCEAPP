using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using FINANCEAPP.Data;
using FINANCEAPP.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IListExcelImportService"/> (SPEC-20-03). Primero valida sin escribir y, al confirmar,
    /// escribe todo en una transacción. Las altas que usa no abren transacción propia porque SQLite no las anida.
    /// </summary>
    public class ListExcelImportService : IListExcelImportService
    {
        private readonly AppDbContext _context;
        private readonly IExcelFileService _excelFile;
        private readonly ICompanyService _companyService;
        private readonly IOperationService _operationService;
        private readonly IDividendService _dividendService;
        private readonly IChartMarkService _chartMarkService;
        private readonly IBenchmarkIndexService _benchmarkIndexService;
        private readonly ICountryService _countryService;
        private readonly IFundService _fundService;
        private readonly IBankService _bankService;
        private readonly ISafeHavenService _safeHavenService;
        private readonly IPropertyService _propertyService;
        private readonly IBudgetService _budgetService;
        private readonly ILogger<ListExcelImportService> _logger;

        public ListExcelImportService(
            AppDbContext context,
            IExcelFileService excelFile,
            ICompanyService companyService,
            IOperationService operationService,
            IDividendService dividendService,
            IChartMarkService chartMarkService,
            IBenchmarkIndexService benchmarkIndexService,
            ICountryService countryService,
            IFundService fundService,
            IBankService bankService,
            ISafeHavenService safeHavenService,
            IPropertyService propertyService,
            IBudgetService budgetService,
            ILogger<ListExcelImportService> logger)
        {
            _context = context;
            _excelFile = excelFile;
            _companyService = companyService;
            _operationService = operationService;
            _dividendService = dividendService;
            _chartMarkService = chartMarkService;
            _benchmarkIndexService = benchmarkIndexService;
            _countryService = countryService;
            _fundService = fundService;
            _bankService = bankService;
            _safeHavenService = safeHavenService;
            _propertyService = propertyService;
            _budgetService = budgetService;
            _logger = logger;
        }

        // ---------------------------------------------------------------- Vista previa y confirmación

        public async Task<ExcelImportPreview> PreviewAsync(ExcelListKind kind, string fileName, byte[] content, string? parentName)
        {
            var analysis = await AnalyzeAsync(kind, content, parentName);
            return new ExcelImportPreview
            {
                Kind = kind,
                ParentName = parentName,
                FileName = fileName,
                Content = content,
                FatalError = analysis.FatalError,
                Warnings = analysis.Warnings,
                Errors = analysis.Errors,
                NewRows = analysis.Inserts.Count,
                ExistingRows = analysis.ExistingRows
            };
        }

        public async Task<BudgetLinesImportPreview> PreviewBudgetLinesAsync(string fileName, byte[] content, IReadOnlyList<BudgetLine> formLines, bool isCurrent)
        {
            var newLines = new List<BudgetLine>();
            var analysis = await AnalyzeBudgetWorkbookAsync(content, a => BuildBudgetLinesForFormAsync(a, formLines, isCurrent, newLines), readHeaders: false);
            return new BudgetLinesImportPreview
            {
                Preview = new ExcelImportPreview
                {
                    Kind = ExcelListKind.Budgets,
                    FileName = fileName,
                    FatalError = analysis.FatalError,
                    Warnings = analysis.Warnings,
                    Errors = analysis.Errors,
                    NewRows = analysis.Inserts.Count,
                    ExistingRows = analysis.ExistingRows
                },
                // Con algún error no entra ninguna línea, como en el resto de importaciones
                NewLines = analysis.FatalError == null && analysis.Errors.Count == 0 ? newLines : new List<BudgetLine>()
            };
        }

        public async Task<ExcelImportResult> CommitAsync(ExcelImportPreview preview)
        {
            if (!preview.CanCommit)
            {
                return ExcelImportResult.Fail("Este fichero no se puede importar. No se ha añadido ninguna fila.");
            }

            string backupFileName;
            try
            {
                backupFileName = await CreateBackupAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al copiar la base de datos antes de importar");
                return ExcelImportResult.Fail("No se pudo hacer la copia de seguridad de la base de datos. No se ha añadido ninguna fila.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            _context.ImportTimestamp = DateTime.Now;
            try
            {
                // Se valida otra vez dentro de la transacción: los datos pueden haber cambiado desde la vista previa
                var analysis = await AnalyzeAsync(preview.Kind, preview.Content, preview.ParentName);
                if (analysis.FatalError != null || analysis.Errors.Count > 0 || analysis.Inserts.Count != preview.NewRows)
                {
                    await transaction.RollbackAsync();
                    return ExcelImportResult.Fail("Los datos han cambiado desde la vista previa. Vuelve a elegir el fichero. No se ha añadido ninguna fila.");
                }

                foreach (var insert in analysis.Inserts)
                {
                    await insert();
                }

                await RecalculateAsync(analysis);
                await transaction.CommitAsync();

                return new ExcelImportResult { Success = true, AddedRows = analysis.Inserts.Count, BackupFileName = backupFileName };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al importar la lista {Kind}", preview.Kind);
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                var reason = ex is InvalidOperationException ? ex.Message : "error al guardar en la base de datos.";
                return ExcelImportResult.Fail($"No se ha añadido ninguna fila. Motivo: {reason}");
            }
            finally
            {
                _context.ImportTimestamp = null;
            }
        }

        private async Task RecalculateAsync(ImportAnalysis analysis)
        {
            foreach (var company in analysis.CompaniesToRecalculate)
            {
                await _companyService.RecalculateTotalInvestedAsync(company);
            }

            foreach (var account in analysis.AccountsToRecalculate)
            {
                await _bankService.RecalculateAccountBalanceAsync(account);
            }

            foreach (var asset in analysis.AssetsToRecalculate)
            {
                await _safeHavenService.RecalculateAssetTotalInTransactionAsync(asset);
            }

            foreach (var property in analysis.PropertiesToRecalculate)
            {
                await _propertyService.RecalculatePropertyTotalsAsync(property);
            }
        }

        // VACUUM INTO da una copia coherente con la BD abierta y solo crea un fichero nuevo (falla si ya existe)
        private async Task<string> CreateBackupAsync()
        {
            var folder = AppEnvironment.ImportBackupsFolder;
            Directory.CreateDirectory(folder);

            var fileName = $"financeapp_{DateTime.Now:yyyyMMdd_HHmmss_fff}.db";
            var sql = "VACUUM INTO '" + Path.Combine(folder, fileName).Replace("'", "''") + "'";
            await _context.Database.ExecuteSqlRawAsync(sql);
            return fileName;
        }

        // ---------------------------------------------------------------- Análisis del fichero

        private async Task<ImportAnalysis> AnalyzeAsync(ExcelListKind kind, byte[] content, string? parentName)
        {
            // Presupuestos: un fichero de dos hojas (SPEC-22-02, RF-9)
            if (kind == ExcelListKind.Budgets)
            {
                return await AnalyzeBudgetWorkbookAsync(content, BuildBudgetHandlersAsync, readHeaders: true);
            }

            var analysis = new ImportAnalysis();
            var definition = ListExcelCatalog.Get(kind);
            if (!definition.CanImport)
            {
                analysis.FatalError = "Esta lista no admite importación.";
                return analysis;
            }

            ExcelSheetData sheet;
            try
            {
                sheet = await Task.Run(() => _excelFile.Read(content));
            }
            catch (ExcelFileException ex)
            {
                analysis.FatalError = ex.Message;
                return analysis;
            }

            var rows = sheet.Rows.Where(r => !r.IsEmpty).ToList();
            if (rows.Count == 0)
            {
                analysis.FatalError = "El fichero está vacío: falta la fila de cabecera.";
                return analysis;
            }

            var headerRow = rows[0];
            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var (index, cell) in headerRow.Cells)
            {
                var header = cell.Text.Trim();
                if (header.Length > 0)
                {
                    columns[header] = index;
                }
            }

            var missing = definition.Columns
                .Where(c => !c.IsCalculated && !columns.ContainsKey(c.Header))
                .Select(c => c.Header)
                .ToList();
            if (missing.Count > 0)
            {
                analysis.FatalError = missing.Count == 1
                    ? $"Falta la columna «{missing[0]}»."
                    : "Faltan las columnas: " + string.Join(", ", missing.Select(m => $"«{m}»")) + ".";
                return analysis;
            }

            var unknown = columns.Keys.Where(h => definition.FindColumn(h) == null).ToList();
            if (unknown.Count > 0)
            {
                analysis.Warnings.Add("Se ignoran las columnas desconocidas: " + string.Join(", ", unknown.Select(u => $"«{u}»")) + ".");
            }

            var handler = await BuildHandlerAsync(kind, analysis);
            foreach (var row in rows.Skip(1))
            {
                var reader = new RowReader(row, columns, definition, parentName);
                handler(reader);

                if (reader.IsExisting)
                {
                    analysis.ExistingRows++;
                }
                else if (reader.Errors.Count > 0)
                {
                    analysis.Errors.AddRange(reader.Errors);
                }
                else if (reader.Insert != null)
                {
                    analysis.Inserts.Add(reader.Insert);
                    reader.AfterAccepted?.Invoke();
                }
            }

            return analysis;
        }

        private Task<Action<RowReader>> BuildHandlerAsync(ExcelListKind kind, ImportAnalysis analysis) => kind switch
        {
            ExcelListKind.Companies => BuildCompaniesAsync(),
            ExcelListKind.Operations => BuildOperationsAsync(analysis),
            ExcelListKind.Dividends => BuildDividendsAsync(),
            ExcelListKind.ChartMarks => BuildChartMarksAsync(),
            ExcelListKind.BenchmarkIndices => BuildBenchmarkIndicesAsync(),
            ExcelListKind.Countries => BuildCountriesAsync(),
            ExcelListKind.Funds => BuildFundsAsync(),
            ExcelListKind.FundOperations => BuildFundOperationsAsync(),
            ExcelListKind.FundValues => BuildFundValuesAsync(),
            ExcelListKind.BankAccounts => BuildBankAccountsAsync(),
            ExcelListKind.BankOperations => BuildBankOperationsAsync(analysis),
            ExcelListKind.SafeHavenAssets => BuildSafeHavenAssetsAsync(),
            ExcelListKind.SafeHavenOperations => BuildSafeHavenOperationsAsync(analysis),
            ExcelListKind.Properties => BuildPropertiesAsync(),
            ExcelListKind.PropertyOperations => BuildPropertyOperationsAsync(analysis),
            _ => throw new InvalidOperationException("Esta lista no admite importación.")
        };

        // ---------------------------------------------------------------- Presupuestos (SPEC-22-02)

        private const string CurrentBudgetWarning = "Hay líneas nuevas con «Generar movimientos» en un presupuesto vigente: crearán sus movimientos atrasados en la siguiente generación.";

        /// <summary>Qué hace cada hoja del fichero de presupuestos con sus filas (RF-9)</summary>
        private sealed class BudgetSheetHandlers
        {
            public Action<RowReader> Headers { get; init; } = _ => { };

            public Action<RowReader> Lines { get; init; } = _ => { };
        }

        /// <summary>Presupuesto al que apunta una fila de la hoja «presupuestos»: uno que ya existe o uno nuevo que crea la importación</summary>
        private sealed class BudgetTarget
        {
            public Budget? Existing { get; init; }

            public Budget? Created { get; init; }
        }

        /// <summary>
        /// Analiza el fichero de dos hojas de presupuestos (RF-9). En el formulario de un presupuesto (<paramref name="readHeaders"/> falso)
        /// la hoja «presupuestos» solo tiene que existir: se ignora.
        /// </summary>
        private async Task<ImportAnalysis> AnalyzeBudgetWorkbookAsync(byte[] content, Func<ImportAnalysis, Task<BudgetSheetHandlers>> buildHandlers, bool readHeaders)
        {
            var analysis = new ImportAnalysis();
            var headersDefinition = ListExcelCatalog.Get(ExcelListKind.Budgets);
            var linesDefinition = headersDefinition.SecondarySheet!;

            IReadOnlyDictionary<string, ExcelSheetData> book;
            try
            {
                book = await Task.Run(() => _excelFile.ReadWorkbook(content));
            }
            catch (ExcelFileException ex)
            {
                analysis.FatalError = ex.Message;
                return analysis;
            }

            if (!book.TryGetValue(headersDefinition.FileName, out var headersSheet) || !book.TryGetValue(linesDefinition.FileName, out var linesSheet))
            {
                analysis.FatalError = $"El fichero debe tener las hojas «{headersDefinition.FileName}» y «{linesDefinition.FileName}». Exporta los presupuestos de nuevo y trabaja con ese fichero.";
                return analysis;
            }

            var handlers = await buildHandlers(analysis);
            if (readHeaders && !ReadSheet(headersSheet, headersDefinition, handlers.Headers, analysis))
            {
                return analysis;
            }

            ReadSheet(linesSheet, linesDefinition, handlers.Lines, analysis);
            return analysis;
        }

        /// <summary>Lee una hoja de un fichero de varias: comprueba su cabecera y aplica el manejador a cada fila. False si el fichero no vale.</summary>
        private static bool ReadSheet(ExcelSheetData sheet, ExcelListDefinition definition, Action<RowReader> handler, ImportAnalysis analysis)
        {
            var sheetName = definition.FileName;
            var rows = sheet.Rows.Where(r => !r.IsEmpty).ToList();
            if (rows.Count == 0)
            {
                analysis.FatalError = $"La hoja «{sheetName}» está vacía: falta la fila de cabecera.";
                return false;
            }

            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var (index, cell) in rows[0].Cells)
            {
                var header = cell.Text.Trim();
                if (header.Length > 0)
                {
                    columns[header] = index;
                }
            }

            var missing = definition.Columns
                .Where(c => !c.IsCalculated && !columns.ContainsKey(c.Header))
                .Select(c => c.Header)
                .ToList();
            if (missing.Count > 0)
            {
                analysis.FatalError = (missing.Count == 1
                    ? $"Falta la columna «{missing[0]}»"
                    : "Faltan las columnas: " + string.Join(", ", missing.Select(m => $"«{m}»"))) + $" en la hoja «{sheetName}».";
                return false;
            }

            var unknown = columns.Keys.Where(h => definition.FindColumn(h) == null).ToList();
            if (unknown.Count > 0)
            {
                analysis.Warnings.Add($"Hoja «{sheetName}»: se ignoran las columnas desconocidas: " + string.Join(", ", unknown.Select(u => $"«{u}»")) + ".");
            }

            foreach (var row in rows.Skip(1))
            {
                var reader = new RowReader(row, columns, definition, null, sheetName);
                handler(reader);

                if (reader.IsExisting)
                {
                    analysis.ExistingRows++;
                }
                else if (reader.Errors.Count > 0)
                {
                    analysis.Errors.AddRange(reader.Errors);
                }
                else if (reader.Insert != null)
                {
                    analysis.Inserts.Add(reader.Insert);
                    reader.AfterAccepted?.Invoke();
                }
            }

            return true;
        }

        /// <summary>
        /// Importar presupuestos en el listado (RF-9). La hoja «presupuestos» va primero y crea los presupuestos que faltan, no vigentes;
        /// la hoja «lineas» añade a cada uno, por su Presupuesto (Id), las líneas que no tiene.
        /// </summary>
        private async Task<BudgetSheetHandlers> BuildBudgetHandlersAsync(ImportAnalysis analysis)
        {
            var budgets = await _context.Budgets.AsNoTracking().ToListAsync();
            var budgetsById = budgets.ToDictionary(b => b.Id);
            var budgetsByKey = budgets.ToLookup(b => BudgetKey(b.Year, b.Description));
            var lines = await _context.BudgetLines.AsNoTracking().ToListAsync();
            var linesById = lines.ToDictionary(l => l.Id);
            var keys = new KeyCounter(lines.Select(l => BudgetLineKey(l.BudgetId, l.Kind, l.Description, l.Amount, l.Periodicity)));
            var usedLineIds = new HashSet<int>();
            var accounts = await StoredBankAccountsAsync();
            var targets = new Dictionary<int, BudgetTarget>();
            var newBudgets = new Dictionary<string, Budget>(StringComparer.Ordinal);

            void Headers(RowReader r)
            {
                var id = r.Int("Id");
                var year = r.Int("Año");
                if (year == null && !r.HasErrors)
                {
                    r.Error("Año", "Este dato es obligatorio.");
                }

                var name = r.Required("Descripción");
                if (r.HasErrors)
                {
                    return;
                }

                r.ErrorIfNotNull("Año", BudgetRules.ValidateBudget(new Budget { Description = name!, Year = year!.Value }));
                if (id.HasValue && targets.ContainsKey(id.Value))
                {
                    r.Error("Id", "Este Id está repetido en la hoja.");
                }

                if (r.HasErrors)
                {
                    return;
                }

                // Por Id; si no, por año y descripción
                Budget? existing = null;
                if (id.HasValue)
                {
                    budgetsById.TryGetValue(id.Value, out existing);
                }

                var key = BudgetKey(year!.Value, name!);
                if (existing == null)
                {
                    var matches = budgetsByKey[key].ToList();
                    if (matches.Count > 1)
                    {
                        r.Error("Descripción", "Hay varios presupuestos con este año y descripción: no se sabe a cuál pertenece la fila.");
                        return;
                    }

                    existing = matches.FirstOrDefault();
                }

                if (existing != null)
                {
                    if (id.HasValue)
                    {
                        targets[id.Value] = new BudgetTarget { Existing = existing };
                    }

                    r.MarkExisting();
                    return;
                }

                // Otra fila del fichero ya creará este presupuesto: es el mismo
                if (newBudgets.TryGetValue(key, out var pending))
                {
                    if (id.HasValue)
                    {
                        targets[id.Value] = new BudgetTarget { Created = pending };
                    }

                    r.MarkExisting();
                    return;
                }

                var created = new Budget { Description = name!, Year = year.Value };
                r.Accept(() => _budgetService.AddImportedAsync(created), () =>
                {
                    newBudgets[key] = created;
                    if (id.HasValue)
                    {
                        targets[id.Value] = new BudgetTarget { Created = created };
                    }
                });
            }

            void LinesRow(RowReader r)
            {
                var budgetId = r.Int("Presupuesto (Id)");
                if (budgetId == null && !r.HasErrors)
                {
                    r.Error("Presupuesto (Id)", "Este dato es obligatorio.");
                }

                var description = r.Text("Descripción");
                var amount = r.Decimal("Precio");
                var id = r.Int("Id");
                var kind = r.Text("Naturaleza");
                var periodicity = r.Text("Periodicidad");
                if (r.HasErrors)
                {
                    return;
                }

                if (!targets.TryGetValue(budgetId!.Value, out var target))
                {
                    r.Error("Presupuesto (Id)", $"No hay ningún presupuesto con el Id {budgetId} en la hoja «presupuestos».");
                    return;
                }

                // El Id reconoce la línea aunque haya cambiado otra celda; la fila existente no se valida ni se aplica
                BudgetLine? lineWithId = null;
                if (id.HasValue)
                {
                    linesById.TryGetValue(id.Value, out lineWithId);
                }

                var existingBudget = target.Existing;
                if (existingBudget != null && lineWithId?.BudgetId == existingBudget.Id && usedLineIds.Add(id!.Value))
                {
                    keys.TryConsume(BudgetLineKey(lineWithId.BudgetId, lineWithId.Kind, lineWithId.Description, lineWithId.Amount, lineWithId.Periodicity));
                    r.MarkExisting();
                    return;
                }

                if (existingBudget != null && description != null && amount != null && kind != null && periodicity != null
                    && keys.TryConsume(BudgetLineKey(existingBudget.Id, kind, description, amount.Value, periodicity)))
                {
                    r.MarkExisting();
                    return;
                }

                // Un Id de otro presupuesto es una copia hecha en el Excel: comparte registro para no repetir periodos
                var line = ReadNewBudgetLine(r, accounts, lineWithId != null && lineWithId.BudgetId != existingBudget?.Id ? lineWithId.SeriesKey : null);

                r.Accept(
                    async () =>
                    {
                        line.BudgetId = target.Existing?.Id ?? target.Created!.Id;
                        await _budgetService.AddImportedLineAsync(line);
                    },
                    () =>
                    {
                        if (existingBudget != null && existingBudget.IsCurrent && line.GenerateMovements && !analysis.Warnings.Contains(CurrentBudgetWarning))
                        {
                            analysis.Warnings.Add(CurrentBudgetWarning);
                        }
                    });
            }

            return new BudgetSheetHandlers { Headers = Headers, Lines = LinesRow };
        }

        /// <summary>
        /// Líneas para el formulario de un presupuesto (RF-8 y RF-9): la hoja «presupuestos» y la columna Presupuesto (Id) se ignoran y una
        /// fila es existente si su Id o sus datos coinciden con una línea del formulario. Las nuevas se reúnen en
        /// <paramref name="newLines"/> y no se escriben.
        /// </summary>
        private async Task<BudgetSheetHandlers> BuildBudgetLinesForFormAsync(ImportAnalysis analysis, IReadOnlyList<BudgetLine> formLines, bool isCurrent, List<BudgetLine> newLines)
        {
            var linesById = (await _context.BudgetLines.AsNoTracking().ToListAsync()).ToDictionary(l => l.Id);
            var formById = formLines.Where(l => l.Id > 0).GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First());
            var keys = new KeyCounter(formLines.Select(l => BudgetLineKey(0, l.Kind, l.Description, l.Amount, l.Periodicity)));
            var usedIds = new HashSet<int>();
            var accounts = await StoredBankAccountsAsync();

            return new BudgetSheetHandlers
            {
                Lines = r =>
                {
                    var description = r.Text("Descripción");
                    var amount = r.Decimal("Precio");
                    var id = r.Int("Id");
                    var kind = r.Text("Naturaleza");
                    var periodicity = r.Text("Periodicidad");
                    if (r.HasErrors)
                    {
                        return;
                    }

                    if (id.HasValue && formById.TryGetValue(id.Value, out var sameLine) && usedIds.Add(id.Value))
                    {
                        keys.TryConsume(BudgetLineKey(0, sameLine.Kind, sameLine.Description, sameLine.Amount, sameLine.Periodicity));
                        r.MarkExisting();
                        return;
                    }

                    if (description != null && amount != null && kind != null && periodicity != null
                        && keys.TryConsume(BudgetLineKey(0, kind, description, amount.Value, periodicity)))
                    {
                        r.MarkExisting();
                        return;
                    }

                    // Un Id de una línea que no está en el formulario (de otro presupuesto, o quitada de este) enlaza la copia con su original
                    BudgetLine? lineWithId = null;
                    if (id.HasValue)
                    {
                        linesById.TryGetValue(id.Value, out lineWithId);
                    }

                    var line = ReadNewBudgetLine(r, accounts, lineWithId?.SeriesKey);
                    r.Accept(
                        () => Task.CompletedTask,
                        () =>
                        {
                            newLines.Add(line);
                            if (isCurrent && line.GenerateMovements && !analysis.Warnings.Contains(CurrentBudgetWarning))
                            {
                                analysis.Warnings.Add(CurrentBudgetWarning);
                            }
                        });
                }
            };
        }

        /// <summary>Lee y valida una línea nueva con las mismas reglas que el formulario (SPEC-22-02, RF-3)</summary>
        private static BudgetLine ReadNewBudgetLine(RowReader r, Dictionary<string, (int Id, string Name)> accounts, int? originLineId)
        {
            foreach (var column in new[] { "Naturaleza", "Periodicidad", "Generar movimientos", "Fecha de generación", "Estatus", "Tipo", "Categoría" })
            {
                r.CheckAllowed(column);
            }

            var account = r.Text("Cuenta bancaria");
            (int Id, string Name) storedAccount = default;
            if (account != null && !accounts.TryGetValue(account, out storedAccount))
            {
                r.Error("Cuenta bancaria", $"No existe la cuenta «{account}».");
            }

            var line = new BudgetLine
            {
                Kind = r.Required("Naturaleza") ?? string.Empty,
                Description = r.Required("Descripción") ?? string.Empty,
                Amount = r.RequiredDecimal("Precio") ?? 0m,
                Periodicity = r.Required("Periodicidad") ?? string.Empty,
                GenerateMovements = r.Required("Generar movimientos") == ListExcelCatalog.BudgetYes,
                GenerationTiming = r.Text("Fecha de generación"),
                Day = r.Int("Día"),
                Month = r.Int("Mes"),
                DateFrom = r.Date("Desde"),
                DateTo = r.Date("Hasta"),
                BankAccountId = storedAccount.Name != null ? storedAccount.Id : null,
                BankAccountName = storedAccount.Name,
                Status = r.Required("Estatus") ?? string.Empty,
                CostType = r.Required("Tipo") ?? string.Empty,
                Category = r.Required("Categoría") ?? string.Empty,
                Notes = r.Text("Notas"),
                OriginLineId = originLineId
            };

            BudgetRules.Normalize(line);
            if (!r.HasErrors)
            {
                r.ErrorIfNotNull("Línea", BudgetRules.ValidateLine(line));
            }

            return line;
        }

        private static string BudgetKey(int year, string description) => $"{year}|{description.Trim()}";

        private static string BudgetLineKey(int budgetId, string kind, string description, decimal amount, string periodicity) =>
            $"{budgetId}|{kind.Trim()}|{description.Trim()}|{Money(amount)}|{periodicity.Trim()}";

        // ---------------------------------------------------------------- Empresas

        private async Task<Action<RowReader>> BuildCompaniesAsync()
        {
            var existing = await _context.CompanyDetails.AsNoTracking().Select(c => new { c.Ticker, c.Name }).ToListAsync();
            var tickers = new HashSet<string>(existing.Select(c => c.Ticker.Trim()), StringComparer.OrdinalIgnoreCase);
            var names = new HashSet<string>(existing.Select(c => c.Name.Trim()), StringComparer.OrdinalIgnoreCase);
            var countries = new HashSet<string>(await _context.Countries.AsNoTracking().Select(c => c.Code).ToListAsync(), StringComparer.OrdinalIgnoreCase);
            var inFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            return r =>
            {
                var ticker = r.Required("Ticker");
                if (r.HasErrors)
                {
                    return;
                }

                if (!inFile.Add(ticker!))
                {
                    r.Error("Ticker", "Este ticker está repetido en el fichero.");
                    return;
                }

                if (tickers.Contains(ticker!))
                {
                    r.MarkExisting();
                    return;
                }

                var name = r.Required("Nombre");
                var countryCode = r.Text("País");
                if (name != null && names.Contains(name))
                {
                    r.Error("Nombre", "Ya existe otra empresa con este nombre y otro ticker.");
                }

                if (countryCode != null && !countries.Contains(countryCode))
                {
                    r.Error("País", $"No existe el país «{countryCode}».");
                }

                var company = new CompanyDetail
                {
                    Name = name ?? string.Empty,
                    Ticker = ticker!,
                    Sector = r.Required("Sector") ?? string.Empty,
                    CountryCode = countryCode,
                    CurrentPrice = r.RequiredDecimal("Precio actual") ?? 0m,
                    DividendYield = r.Decimal("Dividend yield (%)") ?? 0m,
                    NextDividendDate = r.Date("Próxima fecha de dividendo")
                };
                r.ValidateModel(company);
                r.Accept(() => _companyService.AddImportedAsync(company), () =>
                {
                    if (name != null)
                    {
                        names.Add(name);
                    }
                });
            };
        }

        // ---------------------------------------------------------------- Operaciones de acciones

        private async Task<Action<RowReader>> BuildOperationsAsync(ImportAnalysis analysis)
        {
            var existing = await _context.Operations.AsNoTracking().ToListAsync();
            var byId = existing.ToDictionary(o => o.Id);
            var keys = new KeyCounter(existing.Select(OperationKey));
            var usedIds = new HashSet<int>();
            var companies = StoredParents((await _context.CompanyDetails.AsNoTracking().Select(c => new { c.Id, c.Name }).ToListAsync()).Select(c => (c.Id, c.Name)));

            return r =>
            {
                var id = r.Int("Id");
                var company = r.Required("Empresa");
                var type = r.Required("Tipo");
                var date = r.RequiredDate("Fecha apertura");
                var price = r.Decimal("Precio/Acción") ?? 0m;
                var shares = r.Decimal("Nº acciones") ?? 0m;
                var commission = r.Decimal("Comisiones") ?? 0m;
                var amount = r.Decimal("Importe");
                if (r.HasErrors)
                {
                    return;
                }

                amount ??= type == "Compra" ? OperationAmountCalculator.Calculate(price, null, shares, commission) : null;
                var key = OperationKey(company!, type!, date!.Value, shares, price, commission, amount);

                // El Id reconoce una fila aunque una venta parcial haya partido el lote después de exportar
                if (id.HasValue && byId.TryGetValue(id.Value, out var sameId)
                    && sameId.CompanyName.Trim() == company && sameId.Type == type && usedIds.Add(id.Value))
                {
                    keys.TryConsume(OperationKey(sameId));
                    r.MarkExisting();
                    return;
                }

                if (keys.TryConsume(key))
                {
                    r.MarkExisting();
                    return;
                }

                r.CheckAllowed("Tipo");
                if (type == "Venta")
                {
                    r.Error("Tipo", "Una venta nueva no se importa: regístrala desde Operaciones.");
                }

                var closeDate = r.Date("Fecha cierre");
                if (closeDate.HasValue)
                {
                    r.Error("Fecha cierre", "Una operación cerrada nueva no se importa: regístrala desde Operaciones.");
                }

                if (!companies.TryGetValue(company!, out var storedCompany))
                {
                    r.Error("Empresa", $"No existe la empresa «{company}».");
                }

                var exchangeRate = r.Decimal("Tipo de cambio");
                if (exchangeRate.HasValue && exchangeRate.Value <= 0)
                {
                    r.Error("Tipo de cambio", "El tipo de cambio debe ser mayor que 0.");
                }

                var amountError = OperationAmountCalculator.Validate(type, price, null, shares, amount ?? 0m);
                if (amountError != null)
                {
                    r.Error("Importe", amountError);
                }

                var operation = new Operation
                {
                    CompanyId = storedCompany.Id,
                    CompanyName = storedCompany.Name ?? company!,
                    Type = type!,
                    Date = date.Value.Date,
                    PricePerShare = price,
                    NumberOfShares = shares,
                    Commission = commission,
                    Amount = amount ?? 0m,
                    ExchangeRate = exchangeRate
                };
                r.ValidateModel(operation);
                r.Accept(() => _operationService.AddImportedAsync(operation), () => analysis.CompaniesToRecalculate.Add(storedCompany.Id));
            };
        }

        private static string OperationKey(Operation o) =>
            OperationKey(o.CompanyName, o.Type, o.Date, o.NumberOfShares, o.PricePerShare, o.Commission, o.Amount);

        private static string OperationKey(string company, string type, DateTime date, decimal shares, decimal price, decimal commission, decimal? amount) =>
            string.Join('|', company.Trim(), type, Day(date), Money(shares), Money(price), Money(commission), amount.HasValue ? Money(amount.Value) : string.Empty);

        // ---------------------------------------------------------------- Dividendos

        private async Task<Action<RowReader>> BuildDividendsAsync()
        {
            var companies = await _context.CompanyDetails.AsNoTracking().Select(c => new { c.Id, c.Ticker }).ToListAsync();
            var idByTicker = companies.GroupBy(c => c.Ticker.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var existing = (await _context.DividendPayments.AsNoTracking().Select(d => new { d.CompanyId, d.PaymentDate }).ToListAsync())
                .Select(d => $"{d.CompanyId}|{Day(d.PaymentDate)}")
                .ToHashSet();
            var inFile = new HashSet<string>();

            return r =>
            {
                var ticker = r.Required("Ticker");
                var paymentDate = r.RequiredDate("Fecha de pago");
                if (r.HasErrors)
                {
                    return;
                }

                if (!idByTicker.TryGetValue(ticker!, out var companyId))
                {
                    r.Error("Ticker", $"No existe ninguna empresa con el ticker «{ticker}».");
                    return;
                }

                var key = $"{companyId}|{Day(paymentDate!.Value)}";
                if (!inFile.Add(key))
                {
                    r.Error("Fecha de pago", "Esta empresa y fecha de pago están repetidas en el fichero.");
                    return;
                }

                if (existing.Contains(key))
                {
                    r.MarkExisting();
                    return;
                }

                r.CheckAllowed("Estado");
                if (r.Text("Estado") == DividendPaymentRules.StatusCollected)
                {
                    r.Error("Estado", "Un dividendo Cobrado nuevo no se importa: genera la operación desde Dividendos.");
                }

                var input = new DividendPaymentInput
                {
                    CompanyId = companyId,
                    PaymentDate = paymentDate.Value.Date,
                    ExDividendDate = r.Date("Ex-dividendo")?.Date,
                    AmountPerShare = r.Decimal("Importe por acción"),
                    NumberOfShares = r.Decimal("Nº acciones") ?? 0m,
                    DividendPercent = r.Decimal("% dividendo"),
                    Notes = r.Text("Notas")
                };
                if (!r.HasErrors)
                {
                    r.ErrorIfNotNull("Importe por acción", DividendPaymentRules.Validate(input));
                }

                r.Accept(async () => ThrowIfFailed((await _dividendService.CreateAsync(input)).ErrorMessage));
            };
        }

        // ---------------------------------------------------------------- Marcas

        private async Task<Action<RowReader>> BuildChartMarksAsync()
        {
            const string globalKey = "";
            const string orphanKey = "?";

            var companies = await _context.CompanyDetails.AsNoTracking().Select(c => new { c.Id, c.Ticker }).ToListAsync();
            var tickerById = companies.ToDictionary(c => c.Id, c => c.Ticker.Trim().ToUpperInvariant());
            var idByTicker = companies.GroupBy(c => c.Ticker.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

            var existingMarks = await _context.ChartMarks.AsNoTracking().ToListAsync();
            var keys = new KeyCounter(existingMarks.Select(m =>
            {
                var owner = m.CompanyId == null ? globalKey : tickerById.GetValueOrDefault(m.CompanyId.Value, orphanKey);
                return MarkKey(owner, m.Date, m.Description);
            }));

            return r =>
            {
                var date = r.RequiredDate("Fecha");
                var description = r.Text("Descripción") ?? string.Empty;
                var ticker = r.Text("Ticker");
                var companyName = r.Text("Empresa");
                if (r.HasErrors)
                {
                    return;
                }

                // Sin ticker y con nombre: la empresa de la marca ya no existe
                var owner = ticker?.ToUpperInvariant() ?? (companyName == null ? globalKey : orphanKey);
                if (keys.TryConsume(MarkKey(owner, date!.Value, description)))
                {
                    r.MarkExisting();
                    return;
                }

                var companyId = 0;
                if (owner == orphanKey || (ticker != null && !idByTicker.TryGetValue(ticker, out companyId)))
                {
                    r.Error("Ticker", "No existe la empresa de esta marca. Déjala sin empresa ni ticker si es Global.");
                    return;
                }

                r.CheckAllowed("Estado");
                var isInactive = r.Text("Estado") == ListExcelCatalog.MarkInactive;
                var input = new ChartMarkInput { Date = date.Value.Date, Description = description, IsGlobal = ticker == null };
                r.ErrorIfNotNull("Descripción", ChartMarkService.ValidateInput(input));

                r.Accept(async () =>
                {
                    var result = await _chartMarkService.CreateAsync(companyId, input);
                    ThrowIfFailed(result.ErrorMessage);
                    if (isInactive && result.Mark != null)
                    {
                        ThrowIfFailed((await _chartMarkService.SetActiveAsync(result.Mark.Id, false)).ErrorMessage);
                    }
                });
            };
        }

        private static string MarkKey(string owner, DateTime date, string description) =>
            string.Join('|', owner, Day(date), description.Trim());

        // ---------------------------------------------------------------- Índices y países

        private async Task<Action<RowReader>> BuildBenchmarkIndicesAsync()
        {
            var symbols = new HashSet<string>(await _context.BenchmarkIndices.AsNoTracking().Select(i => i.Symbol).ToListAsync(), StringComparer.OrdinalIgnoreCase);
            var inFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            return r =>
            {
                var symbol = r.Required("Símbolo");
                if (r.HasErrors)
                {
                    return;
                }

                if (!inFile.Add(symbol!))
                {
                    r.Error("Símbolo", "Este símbolo está repetido en el fichero.");
                    return;
                }

                if (symbols.Contains(symbol!))
                {
                    r.MarkExisting();
                    return;
                }

                var input = new BenchmarkIndexInput { Name = r.Text("Nombre") ?? string.Empty, Symbol = symbol! };
                r.ErrorIfNotNull("Nombre", BenchmarkIndexService.ValidateInput(input));
                r.Accept(async () => ThrowIfFailed((await _benchmarkIndexService.CreateAsync(input)).ErrorMessage));
            };
        }

        private async Task<Action<RowReader>> BuildCountriesAsync()
        {
            var existing = await _context.Countries.AsNoTracking().Select(c => new { c.Code, c.Name }).ToListAsync();
            var codes = new HashSet<string>(existing.Select(c => c.Code), StringComparer.OrdinalIgnoreCase);
            var names = new HashSet<string>(existing.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
            var inFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            return r =>
            {
                var code = r.Required("Código");
                if (r.HasErrors)
                {
                    return;
                }

                if (!inFile.Add(code!))
                {
                    r.Error("Código", "Este código está repetido en el fichero.");
                    return;
                }

                if (codes.Contains(code!))
                {
                    r.MarkExisting();
                    return;
                }

                var country = new Country
                {
                    Code = code!,
                    Name = r.Text("Nombre") ?? string.Empty,
                    Region = r.Text("Región") ?? string.Empty,
                    CurrencyCode = r.Text("Divisa") ?? string.Empty
                };
                r.ErrorIfNotNull("Código", CountryService.Validate(country, requireCode: true));
                if (names.Contains(country.Name))
                {
                    r.Error("Nombre", "Ya existe un país con ese nombre.");
                }

                r.Accept(async () => ThrowIfFailed((await _countryService.CreateAsync(country)).ErrorMessage), () => names.Add(country.Name));
            };
        }

        // ---------------------------------------------------------------- Fondos

        private async Task<Action<RowReader>> BuildFundsAsync()
        {
            var names = new HashSet<string>((await _context.Funds.AsNoTracking().Select(f => f.Name).ToListAsync()).Select(n => n.Trim()), StringComparer.Ordinal);
            var inFile = new HashSet<string>(StringComparer.Ordinal);

            return r =>
            {
                var name = r.Required("Nombre");
                if (!ClassifyByUniqueName(r, "Nombre", name, inFile, names))
                {
                    return;
                }

                r.CheckAllowed("Tipo");
                var fund = new Fund
                {
                    Name = name!,
                    FundType = r.Required("Tipo") ?? string.Empty,
                    Manager = r.Text("Gestor"),
                    ISIN = r.Text("ISIN"),
                    TER = r.Decimal("TER (%)") ?? 0m,
                    HistoricalReturn = r.Decimal("Rentabilidad histórica (%)") ?? 0m,
                    TotalInvested = r.Decimal("Total invertido") ?? 0m,
                    CurrentValue = r.Decimal("Valor actual") ?? 0m
                };
                r.ValidateModel(fund);
                r.Accept(() => _fundService.CreateFundAsync(fund));
            };
        }

        private async Task<Action<RowReader>> BuildFundOperationsAsync()
        {
            var funds = StoredParents((await _context.Funds.AsNoTracking().Select(f => new { f.Id, f.Name }).ToListAsync()).Select(f => (f.Id, f.Name)));
            var keys = new KeyCounter((await _context.FundOperations.AsNoTracking().ToListAsync())
                .Select(o => FundOperationKey(o.FundName, o.Type, o.Date, o.Amount)));

            return r =>
            {
                var fund = r.Required("Fondo");
                var type = r.Required("Tipo");
                var date = r.RequiredDate("Fecha");
                var amount = r.RequiredDecimal("Importe");
                r.CheckParent();
                if (r.HasErrors)
                {
                    return;
                }

                if (keys.TryConsume(FundOperationKey(fund!, type!, date!.Value, amount!.Value)))
                {
                    r.MarkExisting();
                    return;
                }

                r.CheckAllowed("Tipo");
                if (!funds.TryGetValue(fund!, out var storedFund))
                {
                    r.Error("Fondo", $"No existe el fondo «{fund}».");
                }

                var operation = new FundOperation { FundId = storedFund.Id, FundName = storedFund.Name ?? fund!, Type = type!, Amount = amount.Value, Date = date.Value.Date };
                r.ValidateModel(operation);
                r.Accept(() => _fundService.CreateOperationAsync(operation));
            };
        }

        private static string FundOperationKey(string fund, string type, DateTime date, decimal amount) =>
            string.Join('|', fund.Trim(), type, Day(date), Money(amount));

        private async Task<Action<RowReader>> BuildFundValuesAsync()
        {
            var funds = StoredParents((await _context.Funds.AsNoTracking().Select(f => new { f.Id, f.Name }).ToListAsync()).Select(f => (f.Id, f.Name)));
            var keys = new KeyCounter((await _context.FundValueHistories.AsNoTracking().ToListAsync())
                .Select(v => FundValueKey(v.FundName, v.Date, v.Value)));

            return r =>
            {
                var fund = r.Required("Fondo");
                var date = r.RequiredDate("Fecha");
                var value = r.RequiredDecimal("Valor");
                r.CheckParent();
                if (r.HasErrors)
                {
                    return;
                }

                if (keys.TryConsume(FundValueKey(fund!, date!.Value, value!.Value)))
                {
                    r.MarkExisting();
                    return;
                }

                if (!funds.TryGetValue(fund!, out var storedFund))
                {
                    r.Error("Fondo", $"No existe el fondo «{fund}».");
                }

                var notes = r.Text("Notas");
                r.ValidateModel(new FundValueHistory { FundId = storedFund.Id, FundName = storedFund.Name ?? fund!, Date = date.Value, Value = value.Value, Notes = notes });
                var day = date.Value.Date;
                var amount = value.Value;
                r.Accept(() => _fundService.AddImportedValueAsync(storedFund.Id, amount, day, notes));
            };
        }

        private static string FundValueKey(string fund, DateTime date, decimal value) =>
            string.Join('|', fund.Trim(), Day(date), Money(value));

        // ---------------------------------------------------------------- Banco

        private async Task<Action<RowReader>> BuildBankAccountsAsync()
        {
            var names = new HashSet<string>((await _context.BankAccounts.AsNoTracking().Select(a => a.Name).ToListAsync()).Select(n => n.Trim()), StringComparer.Ordinal);
            var inFile = new HashSet<string>(StringComparer.Ordinal);

            return r =>
            {
                var name = r.Required("Nombre");
                if (!ClassifyByUniqueName(r, "Nombre", name, inFile, names))
                {
                    return;
                }

                r.CheckAllowed("Tipo");
                var account = new BankAccount
                {
                    Name = name!,
                    BankName = r.Required("Banco") ?? string.Empty,
                    IBAN = r.Text("IBAN"),
                    AccountType = r.Required("Tipo") ?? string.Empty,
                    // El alta toma el saldo escrito como saldo inicial
                    CurrentBalance = r.Decimal("Saldo inicial") ?? 0m
                };
                r.ValidateModel(account);
                r.Accept(() => _bankService.CreateBankAccountAsync(account));
            };
        }

        private async Task<Dictionary<string, (int Id, string Name)>> StoredBankAccountsAsync() =>
            StoredParents((await _context.BankAccounts.AsNoTracking().Select(a => new { a.Id, a.Name }).ToListAsync()).Select(a => (a.Id, a.Name)));

        private async Task<Action<RowReader>> BuildBankOperationsAsync(ImportAnalysis analysis)
        {
            var accounts = await StoredBankAccountsAsync();
            var keys = new KeyCounter((await _context.BankOperations.AsNoTracking().ToListAsync())
                .Select(o => BankOperationKey(o.AccountName, o.Type, o.Date, o.Amount, o.Description)));

            return r =>
            {
                var account = r.Required("Cuenta");
                var type = r.Required("Tipo");
                var date = r.RequiredDate("Fecha");
                var amount = r.RequiredDecimal("Importe");
                var description = r.Text("Descripción");
                r.CheckParent();
                if (r.HasErrors)
                {
                    return;
                }

                if (keys.TryConsume(BankOperationKey(account!, type!, date!.Value, amount!.Value, description)))
                {
                    r.MarkExisting();
                    return;
                }

                r.CheckAllowed("Tipo");
                if (type is "Traspaso Entrada" or "Traspaso Salida")
                {
                    r.Error("Tipo", "Un traspaso nuevo no se importa: créalo desde Cuentas bancarias.");
                }

                if (!accounts.TryGetValue(account!, out var storedAccount))
                {
                    r.Error("Cuenta", $"No existe la cuenta «{account}».");
                }

                if (amount.Value == 0)
                {
                    r.Error("Importe", "El importe debe ser mayor que 0.");
                }

                var operation = new BankOperation
                {
                    BankAccountId = storedAccount.Id,
                    AccountName = storedAccount.Name ?? account!,
                    Type = type!,
                    Amount = Math.Abs(amount.Value),
                    Date = date.Value.Date,
                    Description = description
                };
                r.ValidateModel(operation);
                r.Accept(() => _bankService.AddImportedOperationAsync(operation), () => analysis.AccountsToRecalculate.Add(storedAccount.Id));
            };
        }

        private static string BankOperationKey(string account, string type, DateTime date, decimal amount, string? description) =>
            string.Join('|', account.Trim(), type, Day(date), Money(Math.Abs(amount)), description?.Trim() ?? string.Empty);

        // ---------------------------------------------------------------- Activos refugio

        private async Task<Action<RowReader>> BuildSafeHavenAssetsAsync()
        {
            var names = new HashSet<string>((await _context.SafeHavenAssets.AsNoTracking().Select(a => a.Name).ToListAsync()).Select(n => n.Trim()), StringComparer.Ordinal);
            var inFile = new HashSet<string>(StringComparer.Ordinal);

            return r =>
            {
                var name = r.Required("Nombre");
                if (!ClassifyByUniqueName(r, "Nombre", name, inFile, names))
                {
                    return;
                }

                r.CheckAllowed("Tipo de activo");
                var asset = new SafeHavenAsset
                {
                    Name = name!,
                    AssetType = r.Required("Tipo de activo") ?? string.Empty,
                    CurrentValue = r.Decimal("Valor actual") ?? 0m
                };
                r.ValidateModel(asset);
                r.Accept(() => _safeHavenService.CreateAssetAsync(asset));
            };
        }

        private async Task<Action<RowReader>> BuildSafeHavenOperationsAsync(ImportAnalysis analysis)
        {
            var assets = StoredParents((await _context.SafeHavenAssets.AsNoTracking().Select(a => new { a.Id, a.Name }).ToListAsync()).Select(a => (a.Id, a.Name)));
            var keys = new KeyCounter((await _context.SafeHavenOperations.AsNoTracking().ToListAsync())
                .Select(o => FundOperationKey(o.AssetName, o.Type, o.Date, Math.Abs(o.Amount))));

            return r =>
            {
                var asset = r.Required("Activo");
                var type = r.Required("Tipo");
                var date = r.RequiredDate("Fecha");
                var amount = r.RequiredDecimal("Importe");
                r.CheckParent();
                if (r.HasErrors)
                {
                    return;
                }

                if (keys.TryConsume(FundOperationKey(asset!, type!, date!.Value, Math.Abs(amount!.Value))))
                {
                    r.MarkExisting();
                    return;
                }

                r.CheckAllowed("Tipo");
                if (!assets.TryGetValue(asset!, out var storedAsset))
                {
                    r.Error("Activo", $"No existe el activo «{asset}».");
                }

                if (amount.Value == 0)
                {
                    r.Error("Importe", "El importe debe ser mayor que 0.");
                }

                var operation = new SafeHavenOperation { AssetId = storedAsset.Id, AssetName = storedAsset.Name ?? asset!, Type = type!, Amount = Math.Abs(amount.Value), Date = date.Value.Date };
                r.ValidateModel(operation);
                r.Accept(() => _safeHavenService.AddImportedOperationAsync(operation), () => analysis.AssetsToRecalculate.Add(storedAsset.Id));
            };
        }

        // ---------------------------------------------------------------- Inmuebles

        private async Task<Action<RowReader>> BuildPropertiesAsync()
        {
            var names = new HashSet<string>((await _context.Properties.AsNoTracking().Select(p => p.Name).ToListAsync()).Select(n => n.Trim()), StringComparer.Ordinal);
            var inFile = new HashSet<string>(StringComparer.Ordinal);

            return r =>
            {
                var name = r.Required("Nombre");
                if (!ClassifyByUniqueName(r, "Nombre", name, inFile, names))
                {
                    return;
                }

                r.CheckAllowed("Tipo");
                r.CheckAllowed("Estado");
                var status = r.Required("Estado");
                if (status == "Vendida")
                {
                    r.Error("Estado", "Un inmueble vendido nuevo no se importa: la venta se hace desde Inmuebles.");
                }

                var property = new Property
                {
                    Name = name!,
                    PropertyType = r.Required("Tipo") ?? string.Empty,
                    Address = r.Text("Dirección"),
                    PurchasePrice = r.RequiredDecimal("Precio compra") ?? 0m,
                    PurchaseDate = r.RequiredDate("Fecha compra")?.Date ?? default,
                    CurrentValue = r.Decimal("Valor actual"),
                    Status = status ?? string.Empty,
                    MonthlyRent = r.Decimal("Renta mensual")
                };
                r.ValidateModel(property);
                r.Accept(() => _propertyService.CreatePropertyAsync(property));
            };
        }

        private async Task<Action<RowReader>> BuildPropertyOperationsAsync(ImportAnalysis analysis)
        {
            var properties = StoredParents((await _context.Properties.AsNoTracking().Select(p => new { p.Id, p.Name }).ToListAsync()).Select(p => (p.Id, p.Name)));
            var keys = new KeyCounter((await _context.PropertyOperations.AsNoTracking().ToListAsync())
                .Select(o => PropertyOperationKey(o.PropertyName, o.Category, o.Type, o.Date, o.Amount, o.Description)));

            return r =>
            {
                var property = r.Required("Inmueble");
                var category = r.Required("Categoría");
                var type = r.Required("Tipo");
                var date = r.RequiredDate("Fecha");
                var amount = r.RequiredDecimal("Importe");
                var description = r.Text("Descripción");
                r.CheckParent();
                if (r.HasErrors)
                {
                    return;
                }

                if (keys.TryConsume(PropertyOperationKey(property!, category!, type!, date!.Value, amount!.Value, description)))
                {
                    r.MarkExisting();
                    return;
                }

                r.CheckAllowed("Categoría");
                if (ListExcelCatalog.PropertyTypesByCategory.TryGetValue(category!, out var allowedTypes) && !allowedTypes.Contains(type))
                {
                    r.Error("Tipo", $"«{type}» no es válido en {category}. Usa: {string.Join(", ", allowedTypes)}.");
                }

                if (!properties.TryGetValue(property!, out var storedProperty))
                {
                    r.Error("Inmueble", $"No existe el inmueble «{property}».");
                }

                if (amount.Value == 0)
                {
                    r.Error("Importe", "El importe debe ser mayor que 0.");
                }

                var operation = new PropertyOperation
                {
                    PropertyId = storedProperty.Id,
                    PropertyName = storedProperty.Name ?? property!,
                    Category = category!,
                    Type = type!,
                    Amount = Math.Abs(amount.Value),
                    Date = date.Value.Date,
                    Description = description
                };
                r.ValidateModel(operation);
                r.Accept(() => _propertyService.AddImportedOperationAsync(operation), () => analysis.PropertiesToRecalculate.Add(storedProperty.Id));
            };
        }

        private static string PropertyOperationKey(string property, string category, string type, DateTime date, decimal amount, string? description) =>
            string.Join('|', property.Trim(), category, type, Day(date), Money(Math.Abs(amount)), description?.Trim() ?? string.Empty);

        // ---------------------------------------------------------------- Utilidades

        /// <summary>
        /// Nombre sin espacios sobrantes → nombre guardado. Hay nombres antiguos con espacios al final y las operaciones
        /// se enlazan por el texto exacto: se compara sin ellos, pero se enlaza siempre con el guardado.
        /// </summary>
        private static Dictionary<string, string> StoredNames(IEnumerable<string> names) => names
            .GroupBy(n => n.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        /// <summary>Como <see cref="StoredNames"/>, pero con el Id del padre para enlazar por él (SPEC-19-01)</summary>
        private static Dictionary<string, (int Id, string Name)> StoredParents(IEnumerable<(int Id, string Name)> parents) => parents
            .GroupBy(p => p.Name.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        /// <summary>Devuelve true si la fila es nueva; si está repetida en el fichero o ya existe, deja la fila clasificada</summary>
        private static bool ClassifyByUniqueName(RowReader r, string column, string? name, HashSet<string> inFile, HashSet<string> existing)
        {
            if (r.HasErrors)
            {
                return false;
            }

            if (!inFile.Add(name!))
            {
                r.Error(column, "Este nombre está repetido en el fichero.");
                return false;
            }

            if (existing.Contains(name!))
            {
                r.MarkExisting();
                return false;
            }

            return true;
        }

        private static void ThrowIfFailed(string? errorMessage)
        {
            if (!string.IsNullOrEmpty(errorMessage))
            {
                throw new InvalidOperationException(errorMessage);
            }
        }

        private static string Day(DateTime date) => date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        // SQLite puede devolver reales con más decimales: se compara siempre a 2 decimales (SPEC-02-08)
        private static string Money(decimal value) => decimal.Round(value, 2).ToString("0.00", CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- Clases auxiliares

        private sealed class ImportAnalysis
        {
            public string? FatalError { get; set; }

            public List<string> Warnings { get; } = new();

            public List<ExcelImportRowError> Errors { get; } = new();

            public int ExistingRows { get; set; }

            public List<Func<Task>> Inserts { get; } = new();

            public HashSet<int> CompaniesToRecalculate { get; } = new();

            public HashSet<int> AccountsToRecalculate { get; } = new();

            public HashSet<int> AssetsToRecalculate { get; } = new();

            public HashSet<int> PropertiesToRecalculate { get; } = new();
        }

        /// <summary>Claves existentes con su cantidad: cada fila del fichero consume una</summary>
        private sealed class KeyCounter
        {
            private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

            public KeyCounter(IEnumerable<string> keys)
            {
                foreach (var key in keys)
                {
                    _counts[key] = _counts.GetValueOrDefault(key) + 1;
                }
            }

            public bool TryConsume(string key)
            {
                if (_counts.GetValueOrDefault(key) <= 0)
                {
                    return false;
                }

                _counts[key]--;
                return true;
            }
        }

        /// <summary>Lee y valida las celdas de una fila; acumula los errores y deja la fila clasificada</summary>
        private sealed class RowReader
        {
            private static readonly Regex Thousands = new(@"^-?\d{1,3}([.,]\d{3})+$", RegexOptions.Compiled);
            private static readonly string[] DateFormats =
            {
                "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm", "d/M/yyyy H:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm:ss"
            };

            private readonly ExcelRowData _row;
            private readonly Dictionary<string, int> _columns;
            private readonly ExcelListDefinition _definition;
            private readonly string? _parentName;
            private readonly string? _sheetName;

            public RowReader(ExcelRowData row, Dictionary<string, int> columns, ExcelListDefinition definition, string? parentName, string? sheetName = null)
            {
                _row = row;
                _columns = columns;
                _definition = definition;
                _parentName = parentName;
                _sheetName = sheetName;
            }

            public List<ExcelImportRowError> Errors { get; } = new();

            public bool HasErrors => Errors.Count > 0;

            public bool IsExisting { get; private set; }

            public Func<Task>? Insert { get; private set; }

            public Action? AfterAccepted { get; private set; }

            public void MarkExisting() => IsExisting = true;

            public void Accept(Func<Task> insert, Action? afterAccepted = null)
            {
                Insert = insert;
                AfterAccepted = afterAccepted;
            }

            public void Error(string column, string message) => Errors.Add(new ExcelImportRowError(_row.RowNumber, column, message, _sheetName));

            public void ErrorIfNotNull(string column, string? message)
            {
                if (message != null)
                {
                    Error(column, message);
                }
            }

            private ExcelCell? Cell(string column)
            {
                var cell = _columns.TryGetValue(column, out var index) && _row.Cells.TryGetValue(index, out var found) ? found : null;
                if (cell == null || string.IsNullOrWhiteSpace(cell.Text))
                {
                    return null;
                }

                if (cell.Kind == ExcelCellKind.Error)
                {
                    Error(column, $"La celda contiene un error de Excel ({cell.Text}).");
                    return null;
                }

                return cell;
            }

            public string? Text(string column) => Cell(column)?.Text.Trim();

            public string? Required(string column)
            {
                var value = Text(column);
                if (value == null)
                {
                    Error(column, "Este dato es obligatorio.");
                }

                return value;
            }

            public int? Int(string column)
            {
                var cell = Cell(column);
                if (cell == null)
                {
                    return null;
                }

                if (decimal.TryParse(cell.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number == decimal.Truncate(number)
                    && number >= int.MinValue && number <= int.MaxValue)
                {
                    return (int)number;
                }

                Error(column, $"«{cell.Text}» no es un número entero.");
                return null;
            }

            public decimal? Decimal(string column)
            {
                var cell = Cell(column);
                if (cell == null)
                {
                    return null;
                }

                if (cell.Kind == ExcelCellKind.Number
                    && decimal.TryParse(cell.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    return number;
                }

                var parsed = ParseTextNumber(cell.Text);
                if (parsed == null)
                {
                    Error(column, $"«{cell.Text}» no es un número válido o es ambiguo: escribe el número en una celda numérica.");
                }

                return parsed;
            }

            public decimal? RequiredDecimal(string column)
            {
                var value = Decimal(column);
                if (value == null && Cell(column) == null && !Errors.Any(e => e.Column == column))
                {
                    Error(column, "Este dato es obligatorio.");
                }

                return value;
            }

            public DateTime? Date(string column)
            {
                var cell = Cell(column);
                if (cell == null)
                {
                    return null;
                }

                if (cell.Kind == ExcelCellKind.Number
                    && double.TryParse(cell.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial)
                    && serial >= 1 && serial <= 2958465)
                {
                    return DateTime.FromOADate(serial);
                }

                if (DateTime.TryParseExact(cell.Text.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    return date;
                }

                Error(column, $"«{cell.Text}» no es una fecha válida (usa dd/mm/aaaa).");
                return null;
            }

            public DateTime? RequiredDate(string column)
            {
                var value = Date(column);
                if (value == null && Cell(column) == null && !Errors.Any(e => e.Column == column))
                {
                    Error(column, "Este dato es obligatorio.");
                }

                return value;
            }

            /// <summary>Comprueba que el texto de la celda sea uno de los literales exactos de la columna</summary>
            public void CheckAllowed(string column)
            {
                var value = Text(column);
                var allowed = _definition.FindColumn(column)?.AllowedValues;
                if (value != null && allowed != null && !allowed.Contains(value, StringComparer.Ordinal))
                {
                    Error(column, $"«{value}» no es válido. Usa: {string.Join(", ", allowed)}.");
                }
            }

            /// <summary>En una sublista, la fila debe ser del elemento desde el que se importa</summary>
            public void CheckParent()
            {
                if (_parentName == null || _definition.ParentColumn == null)
                {
                    return;
                }

                var value = Text(_definition.ParentColumn);
                if (value != null && value != _parentName.Trim())
                {
                    Error(_definition.ParentColumn, $"Esta fila es de «{value}» y estás importando en «{_parentName}».");
                }
            }

            /// <summary>Aplica las anotaciones del modelo, con sus mensajes en español</summary>
            public void ValidateModel(object model)
            {
                var results = new List<ValidationResult>();
                if (Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true))
                {
                    return;
                }

                foreach (var result in results)
                {
                    if (!Errors.Any(e => e.Message == result.ErrorMessage))
                    {
                        Error(string.Join(", ", result.MemberNames), result.ErrorMessage ?? "Dato no válido.");
                    }
                }
            }

            // Número escrito como texto: la coma o el punto decimal se aceptan si no hay ambigüedad (1.234 podría ser mil o 1,234)
            private static decimal? ParseTextNumber(string text)
            {
                var clean = new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());
                if (clean.Length == 0)
                {
                    return null;
                }

                var lastDot = clean.LastIndexOf('.');
                var lastComma = clean.LastIndexOf(',');

                if (lastDot >= 0 && lastComma >= 0)
                {
                    var decimalSeparator = lastDot > lastComma ? '.' : ',';
                    var thousands = decimalSeparator == '.' ? ',' : '.';
                    clean = clean.Replace(thousands.ToString(), string.Empty).Replace(decimalSeparator, '.');
                }
                else if (lastDot >= 0 || lastComma >= 0)
                {
                    var separator = lastDot >= 0 ? '.' : ',';
                    var occurrences = clean.Count(c => c == separator);
                    if (occurrences > 1)
                    {
                        if (!Thousands.IsMatch(clean))
                        {
                            return null;
                        }

                        clean = clean.Replace(separator.ToString(), string.Empty);
                    }
                    else
                    {
                        var digitsAfter = clean.Length - clean.IndexOf(separator) - 1;
                        if (digitsAfter == 3)
                        {
                            return null;
                        }

                        clean = clean.Replace(separator, '.');
                    }
                }

                return decimal.TryParse(clean, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    ? value
                    : null;
            }
        }
    }
}
