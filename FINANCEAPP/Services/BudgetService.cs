using Microsoft.EntityFrameworkCore;
using FINANCEAPP.Data;
using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IBudgetService"/> (SPEC-22-01).
    /// </summary>
    public class BudgetService : IBudgetService
    {
        private readonly AppDbContext _context;
        private readonly IBankService _bankService;
        private readonly IAppSettingsService _appSettings;
        private readonly IModuleService _modules;

        public BudgetService(AppDbContext context, IBankService bankService, IAppSettingsService appSettings, IModuleService modules)
        {
            _context = context;
            _bankService = bankService;
            _appSettings = appSettings;
            _modules = modules;
        }

        public async Task<List<Budget>> GetAllAsync()
        {
            var budgets = await _context.Budgets
                .AsNoTracking()
                .OrderByDescending(b => b.Year)
                .ThenByDescending(b => b.IsCurrent)
                .ThenBy(b => b.Description)
                .ToListAsync();

            var lines = await _context.BudgetLines
                .AsNoTracking()
                .OrderBy(l => l.Id)
                .ToListAsync();

            var linesByBudget = lines.ToLookup(l => l.BudgetId);
            foreach (var budget in budgets)
            {
                budget.Lines = linesByBudget[budget.Id].ToList();
            }

            return budgets;
        }

        public async Task<Budget?> GetByIdAsync(int id)
        {
            var budget = await _context.Budgets.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
            if (budget != null)
            {
                budget.Lines = await _context.BudgetLines
                    .AsNoTracking()
                    .Where(l => l.BudgetId == id)
                    .OrderBy(l => l.Id)
                    .ToListAsync();
            }

            return budget;
        }

        public async Task<BudgetResult> SaveAsync(Budget budget)
        {
            var error = BudgetRules.ValidateBudget(budget);
            if (error != null)
            {
                return BudgetResult.Fail(error);
            }

            foreach (var line in budget.Lines)
            {
                BudgetRules.Normalize(line);
                var lineError = BudgetRules.ValidateLine(line);
                if (lineError != null)
                {
                    var name = string.IsNullOrWhiteSpace(line.Description) ? "sin descripción" : $"«{line.Description}»";
                    return BudgetResult.Fail($"Línea {name}: {lineError}");
                }
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                Budget? entity;
                if (budget.Id == 0)
                {
                    entity = new Budget { CreatedAt = DateTime.Now };
                    _context.Budgets.Add(entity);
                }
                else
                {
                    entity = await _context.Budgets.FirstOrDefaultAsync(b => b.Id == budget.Id);
                    if (entity == null)
                    {
                        await transaction.RollbackAsync();
                        return BudgetResult.Fail("El presupuesto ya no existe.");
                    }
                }

                entity.Description = budget.Description.Trim();
                entity.Year = budget.Year;
                entity.IsCurrent = budget.IsCurrent;
                entity.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();

                await SaveLinesAsync(entity.Id, budget.Lines);

                // Solo un vigente por año (RF-1)
                if (entity.IsCurrent)
                {
                    var others = await _context.Budgets
                        .Where(b => b.Year == entity.Year && b.IsCurrent && b.Id != entity.Id)
                        .ToListAsync();
                    foreach (var other in others)
                    {
                        other.IsCurrent = false;
                        other.UpdatedAt = DateTime.Now;
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return BudgetResult.Ok();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                Console.WriteLine($"Error al guardar el presupuesto: {ex.Message}");
                return BudgetResult.Fail("No se pudo guardar el presupuesto. No se ha modificado ningún dato.");
            }
        }

        /// <summary>Da de alta, actualiza y borra líneas conservando sus Id, de los que depende el registro (RF-9)</summary>
        private async Task SaveLinesAsync(int budgetId, List<BudgetLine> formLines)
        {
            var existing = await _context.BudgetLines.Where(l => l.BudgetId == budgetId).ToListAsync();
            var keptIds = formLines.Where(l => l.Id != 0).Select(l => l.Id).ToHashSet();
            _context.BudgetLines.RemoveRange(existing.Where(l => !keptIds.Contains(l.Id)));

            foreach (var formLine in formLines)
            {
                var entity = formLine.Id == 0 ? null : existing.FirstOrDefault(l => l.Id == formLine.Id);
                if (entity == null)
                {
                    entity = new BudgetLine { BudgetId = budgetId, OriginLineId = formLine.OriginLineId, CreatedAt = DateTime.Now };
                    _context.BudgetLines.Add(entity);
                }

                BudgetRules.CopyValues(formLine, entity);
            }
        }

        public async Task<Budget?> BuildCopyAsync(int id)
        {
            var source = await GetByIdAsync(id);
            if (source == null)
            {
                return null;
            }

            return new Budget
            {
                Description = source.Description,
                Year = source.Year,
                IsCurrent = false,
                Lines = source.Lines.Select(line =>
                {
                    var copy = new BudgetLine { OriginLineId = line.SeriesKey };
                    BudgetRules.CopyValues(line, copy);
                    return copy;
                }).ToList()
            };
        }

        public async Task<BudgetResult> DeleteAsync(int id)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var budget = await _context.Budgets.FirstOrDefaultAsync(b => b.Id == id);
                if (budget == null)
                {
                    await transaction.RollbackAsync();
                    return BudgetResult.Fail("El presupuesto ya no existe.");
                }

                _context.BudgetLines.RemoveRange(await _context.BudgetLines.Where(l => l.BudgetId == id).ToListAsync());
                _context.Budgets.Remove(budget);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return BudgetResult.Ok();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                Console.WriteLine($"Error al borrar el presupuesto: {ex.Message}");
                return BudgetResult.Fail("No se pudo borrar el presupuesto. No se ha modificado ningún dato.");
            }
        }

        public async Task AddImportedAsync(Budget budget)
        {
            budget.IsCurrent = false;
            budget.CreatedAt = DateTime.Now;
            budget.UpdatedAt = DateTime.Now;
            _context.Budgets.Add(budget);
            await _context.SaveChangesAsync();
        }

        public async Task AddImportedLineAsync(BudgetLine line)
        {
            line.CreatedAt = DateTime.Now;
            _context.BudgetLines.Add(line);
            await _context.SaveChangesAsync();
        }

        public async Task<BudgetPendingResult> GetPendingAsync(BudgetSettings? settings = null)
        {
            settings ??= await _appSettings.GetBudgetSettingsAsync();
            if (!settings.DateFrom.HasValue)
            {
                return new BudgetPendingResult { MissingDateFrom = true };
            }

            var currentBudgets = (await GetAllAsync()).Where(b => b.IsCurrent).ToList();
            var generated = (await _context.BudgetGeneratedMovements.AsNoTracking().ToListAsync())
                .ToLookup(g => g.SeriesKey);
            var accounts = (await _bankService.GetAllBankAccountsAsync()).ToDictionary(a => a.Id);

            var items = new List<BudgetPendingItem>();
            var warnings = new List<string>();

            foreach (var budget in currentBudgets)
            {
                foreach (var line in budget.Lines.Where(l => l.GenerateMovements))
                {
                    var dues = GetPendingDues(line, budget.Year, settings, generated[line.SeriesKey].ToList());
                    if (dues.Count == 0)
                    {
                        continue;
                    }

                    var account = ResolveAccount(line, budget.Year, settings, accounts, warnings);
                    if (account == null)
                    {
                        continue;
                    }

                    items.AddRange(dues.Select(due => new BudgetPendingItem
                    {
                        BudgetLineId = line.Id,
                        SeriesKey = line.SeriesKey,
                        PeriodStart = BudgetSchedule.GetPeriodStart(line, due),
                        DueDate = due,
                        Year = budget.Year,
                        Kind = line.Kind,
                        Description = line.Description,
                        Amount = line.Amount,
                        AccountId = account.Id,
                        AccountName = account.Name
                    }));
                }
            }

            return new BudgetPendingResult
            {
                Items = items.OrderBy(i => i.DueDate).ThenBy(i => i.BudgetLineId).ToList(),
                Warnings = warnings
            };
        }

        /// <summary>
        /// Vencimientos de una línea dentro de los rangos, hasta hoy y sin generar. Un periodo cuenta como generado si
        /// tiene fila en el registro o si un movimiento anterior cae dentro de él (la línea cambió de periodicidad).
        /// </summary>
        private static List<DateTime> GetPendingDues(BudgetLine line, int year, BudgetSettings settings, List<BudgetGeneratedMovement> generated)
        {
            var today = DateTime.Today;
            return BudgetSchedule.GetDueDates(line, year)
                .Where(due => due <= today
                              && due >= settings.DateFrom!.Value.Date
                              && (!settings.DateTo.HasValue || due <= settings.DateTo.Value.Date)
                              && (!line.DateFrom.HasValue || due >= line.DateFrom.Value.Date)
                              && (!line.DateTo.HasValue || due <= line.DateTo.Value.Date))
                .Where(due =>
                {
                    var start = BudgetSchedule.GetPeriodStart(line, due);
                    var end = BudgetSchedule.GetPeriodEnd(line, start);
                    return !generated.Any(g => g.PeriodStart == start || (g.DueDate >= start && g.DueDate < end));
                })
                .ToList();
        }

        /// <summary>Cuenta de la línea o la de Configuración; si falta, avisa y la línea se salta (RF-8)</summary>
        private static BankAccount? ResolveAccount(BudgetLine line, int year, BudgetSettings settings, Dictionary<int, BankAccount> accounts, List<string> warnings)
        {
            if (line.BankAccountId.HasValue || !string.IsNullOrWhiteSpace(line.BankAccountName))
            {
                if (line.BankAccountId.HasValue && accounts.TryGetValue(line.BankAccountId.Value, out var lineAccount))
                {
                    return lineAccount;
                }

                warnings.Add($"«{line.Description}» ({year}): la cuenta «{line.BankAccountName?.Trim()}» ya no existe. Sus movimientos siguen pendientes.");
                return null;
            }

            if (settings.DefaultAccountId.HasValue && accounts.TryGetValue(settings.DefaultAccountId.Value, out var defaultAccount))
            {
                return defaultAccount;
            }

            warnings.Add($"«{line.Description}» ({year}): no hay una cuenta por defecto válida en Configuración. Sus movimientos siguen pendientes.");
            return null;
        }

        public async Task<BudgetGenerationResult> GenerateAsync()
        {
            if (!await _modules.IsEnabledAsync(AppModule.Budgets))
            {
                return new BudgetGenerationResult { ErrorMessage = "El módulo Presupuestos está desactivado." };
            }

            if (!await _modules.IsEnabledAsync(AppModule.Bank))
            {
                return new BudgetGenerationResult { ErrorMessage = "Con el módulo Banco desactivado no se generan movimientos." };
            }

            var pending = await GetPendingAsync();

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                foreach (var item in pending.Items)
                {
                    var movement = await _bankService.AddBudgetMovementAsync(
                        item.AccountId,
                        item.Kind,
                        item.Amount,
                        item.DueDate,
                        $"{item.Description} (presupuesto {item.Year})");

                    _context.BudgetGeneratedMovements.Add(new BudgetGeneratedMovement
                    {
                        SeriesKey = item.SeriesKey,
                        PeriodStart = item.PeriodStart,
                        DueDate = item.DueDate,
                        BudgetLineId = item.BudgetLineId,
                        BankOperationId = movement.Id,
                        GeneratedAt = DateTime.Now
                    });
                }

                await _context.SaveChangesAsync();

                foreach (var accountId in pending.Items.Select(i => i.AccountId).Distinct())
                {
                    await _bankService.RecalculateAccountBalanceAsync(accountId);
                }

                var saved = await _appSettings.SaveBudgetLastRunAsync(new BudgetRunInfo
                {
                    At = DateTime.Now,
                    Created = pending.Items.Count,
                    Warnings = pending.Warnings
                });
                if (!saved.Success)
                {
                    throw new InvalidOperationException(saved.ErrorMessage);
                }

                await transaction.CommitAsync();
                return new BudgetGenerationResult { Success = true, Created = pending.Items.Count, Warnings = pending.Warnings };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                Console.WriteLine($"Error al generar los movimientos del presupuesto: {ex.Message}");
                return new BudgetGenerationResult { ErrorMessage = "No se pudieron generar los movimientos. No se ha creado ninguno." };
            }
        }

        public async Task GenerateIfAutomaticAsync()
        {
            var settings = await _appSettings.GetBudgetSettingsAsync();
            if (settings.Automatic)
            {
                await GenerateAsync();
            }
        }
    }
}
