using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using FINANCEAPP.Data;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IRecordLinkService"/> (SPEC-19-01).
    /// </summary>
    public class RecordLinkService : IRecordLinkService
    {
        private readonly AppDbContext _context;
        private readonly ISafeHavenService _safeHavenService;
        private readonly IPropertyService _propertyService;
        private readonly IBankService _bankService;
        private readonly ICompanyService _companyService;

        public RecordLinkService(AppDbContext context, ISafeHavenService safeHavenService, IPropertyService propertyService, IBankService bankService, ICompanyService companyService)
        {
            _context = context;
            _safeHavenService = safeHavenService;
            _propertyService = propertyService;
            _bankService = bankService;
            _companyService = companyService;
        }

        public async Task<List<OrphanRecord>> GetOrphansAsync()
        {
            var orphans = new List<OrphanRecord>();

            orphans.AddRange((await _context.SafeHavenOperations.AsNoTracking().Where(o => o.AssetId == null).ToListAsync())
                .Select(o => new OrphanRecord
                {
                    Kind = RecordLinkKind.SafeHavenOperation,
                    Id = o.Id,
                    KindLabel = "Operación de activo refugio",
                    Date = o.Date,
                    Amount = o.Amount,
                    Type = o.Type,
                    StoredName = o.AssetName
                }));

            orphans.AddRange((await _context.PropertyOperations.AsNoTracking().Where(o => o.PropertyId == null).ToListAsync())
                .Select(o => new OrphanRecord
                {
                    Kind = RecordLinkKind.PropertyOperation,
                    Id = o.Id,
                    KindLabel = "Operación de inmueble",
                    Date = o.Date,
                    Amount = o.Amount,
                    Type = o.Type,
                    StoredName = o.PropertyName
                }));

            orphans.AddRange((await _context.FundOperations.AsNoTracking().Where(o => o.FundId == null).ToListAsync())
                .Select(o => new OrphanRecord
                {
                    Kind = RecordLinkKind.FundOperation,
                    Id = o.Id,
                    KindLabel = "Operación de fondo",
                    Date = o.Date,
                    Amount = o.Amount,
                    Type = o.Type,
                    StoredName = o.FundName
                }));

            orphans.AddRange((await _context.FundValueHistories.AsNoTracking().Where(v => v.FundId == null).ToListAsync())
                .Select(v => new OrphanRecord
                {
                    Kind = RecordLinkKind.FundValueHistory,
                    Id = v.Id,
                    KindLabel = "Valor de fondo",
                    Date = v.Date,
                    Amount = v.Value,
                    Type = "Valor",
                    StoredName = v.FundName
                }));

            orphans.AddRange((await _context.BankOperations.AsNoTracking().Where(o => o.BankAccountId == null).ToListAsync())
                .Select(o => new OrphanRecord
                {
                    Kind = RecordLinkKind.BankOperation,
                    Id = o.Id,
                    KindLabel = "Movimiento de banco",
                    Date = o.Date,
                    Amount = o.Amount,
                    Type = o.Type,
                    StoredName = o.AccountName,
                    BalanceEffect = BankService.GetEffect(o)
                }));

            orphans.AddRange((await _context.Operations.AsNoTracking().Where(o => o.CompanyId == null).ToListAsync())
                .Select(o => new OrphanRecord
                {
                    Kind = RecordLinkKind.CompanyOperation,
                    Id = o.Id,
                    KindLabel = "Operación de empresa",
                    Date = o.Date,
                    Amount = o.Amount,
                    Type = o.Type,
                    StoredName = o.CompanyName
                }));

            return orphans.OrderBy(o => o.Date).ToList();
        }

        public async Task<List<RecordLinkParent>> GetParentsAsync(RecordLinkKind kind) => kind switch
        {
            RecordLinkKind.SafeHavenOperation => (await _context.SafeHavenAssets.AsNoTracking().OrderBy(a => a.Name).ToListAsync())
                .Select(a => new RecordLinkParent(a.Id, a.Name)).ToList(),
            RecordLinkKind.PropertyOperation => (await _context.Properties.AsNoTracking().OrderBy(p => p.Name).ToListAsync())
                .Select(p => new RecordLinkParent(p.Id, p.Name)).ToList(),
            RecordLinkKind.FundOperation or RecordLinkKind.FundValueHistory => (await _context.Funds.AsNoTracking().OrderBy(f => f.Name).ToListAsync())
                .Select(f => new RecordLinkParent(f.Id, f.Name)).ToList(),
            RecordLinkKind.BankOperation => (await _context.BankAccounts.AsNoTracking().OrderBy(a => a.Name).ToListAsync())
                .Select(a => new RecordLinkParent(a.Id, a.Name)).ToList(),
            RecordLinkKind.CompanyOperation => (await _context.CompanyDetails.AsNoTracking().OrderBy(c => c.Name).ToListAsync())
                .Select(c => new RecordLinkParent(c.Id, c.Name)).ToList(),
            _ => new List<RecordLinkParent>()
        };

        public async Task<string?> AssignAsync(RecordLinkKind kind, int recordId, int parentId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var error = kind switch
                {
                    RecordLinkKind.SafeHavenOperation => await AssignSafeHavenOperationAsync(recordId, parentId),
                    RecordLinkKind.PropertyOperation => await AssignPropertyOperationAsync(recordId, parentId),
                    RecordLinkKind.FundOperation => await AssignFundOperationAsync(recordId, parentId),
                    RecordLinkKind.FundValueHistory => await AssignFundValueAsync(recordId, parentId),
                    RecordLinkKind.BankOperation => await AssignBankOperationAsync(recordId, parentId),
                    RecordLinkKind.CompanyOperation => await AssignCompanyOperationAsync(recordId, parentId),
                    _ => "Tipo de registro no válido."
                };

                if (error != null)
                {
                    await transaction.RollbackAsync();
                    return error;
                }

                await transaction.CommitAsync();
                return null;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                Console.WriteLine($"Error al reasignar el registro: {ex.Message}");
                return "No se pudo reasignar el registro. No se ha modificado ningún dato.";
            }
        }

        public async Task<string?> DeleteAsync(RecordLinkKind kind, int recordId)
        {
            try
            {
                return kind switch
                {
                    RecordLinkKind.SafeHavenOperation => await RemoveOrphanAsync(_context.SafeHavenOperations, o => o.Id == recordId && o.AssetId == null),
                    RecordLinkKind.PropertyOperation => await RemoveOrphanAsync(_context.PropertyOperations, o => o.Id == recordId && o.PropertyId == null),
                    RecordLinkKind.FundOperation => await RemoveOrphanAsync(_context.FundOperations, o => o.Id == recordId && o.FundId == null),
                    RecordLinkKind.FundValueHistory => await RemoveOrphanAsync(_context.FundValueHistories, v => v.Id == recordId && v.FundId == null),
                    RecordLinkKind.BankOperation => await RemoveOrphanAsync(_context.BankOperations, o => o.Id == recordId && o.BankAccountId == null
                        && o.SaleHistoryId == null && o.OperationId == null && o.TransferId == null),
                    RecordLinkKind.CompanyOperation => await RemoveOrphanAsync(_context.Operations, o => o.Id == recordId && o.CompanyId == null
                        && o.SaleHistoryId == null && o.OriginOperationId == null
                        && !_context.SalesHistory.Any(s => s.OperationId == recordId)
                        && !_context.DividendPayments.Any(d => d.OperationId == recordId)),
                    _ => "Tipo de registro no válido."
                };
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();
                Console.WriteLine($"Error al eliminar el registro sin enlazar: {ex.Message}");
                return "No se pudo eliminar el registro. No se ha modificado ningún dato.";
            }
        }

        private async Task<string?> RemoveOrphanAsync<T>(DbSet<T> rows, Expression<Func<T, bool>> orphan) where T : class
        {
            var row = await rows.FirstOrDefaultAsync(orphan);
            if (row == null)
            {
                return "Este registro ya tiene dueño o está ligado a otro movimiento: no se puede eliminar aquí.";
            }

            rows.Remove(row);
            await _context.SaveChangesAsync();
            return null;
        }

        private async Task<string?> AssignSafeHavenOperationAsync(int recordId, int parentId)
        {
            var operation = await _context.SafeHavenOperations.FirstOrDefaultAsync(o => o.Id == recordId);
            var asset = await _context.SafeHavenAssets.FirstOrDefaultAsync(a => a.Id == parentId);
            if (operation == null || asset == null)
            {
                return "El registro o el activo ya no existen.";
            }

            operation.AssetId = asset.Id;
            operation.AssetName = asset.Name;
            await _context.SaveChangesAsync();
            await _safeHavenService.RecalculateAssetTotalInTransactionAsync(asset.Id);
            return null;
        }

        private async Task<string?> AssignPropertyOperationAsync(int recordId, int parentId)
        {
            var operation = await _context.PropertyOperations.FirstOrDefaultAsync(o => o.Id == recordId);
            var property = await _context.Properties.FirstOrDefaultAsync(p => p.Id == parentId);
            if (operation == null || property == null)
            {
                return "El registro o el inmueble ya no existen.";
            }

            operation.PropertyId = property.Id;
            operation.PropertyName = property.Name;
            await _context.SaveChangesAsync();
            await _propertyService.RecalculatePropertyTotalsAsync(property.Id);
            return null;
        }

        // Los fondos no recalculan totales desde sus operaciones (TotalInvested se escribe a mano)
        private async Task<string?> AssignFundOperationAsync(int recordId, int parentId)
        {
            var operation = await _context.FundOperations.FirstOrDefaultAsync(o => o.Id == recordId);
            var fund = await _context.Funds.FirstOrDefaultAsync(f => f.Id == parentId);
            if (operation == null || fund == null)
            {
                return "El registro o el fondo ya no existen.";
            }

            operation.FundId = fund.Id;
            operation.FundName = fund.Name;
            await _context.SaveChangesAsync();
            return null;
        }

        // Un valor antiguo recuperado no cambia el valor actual del fondo
        private async Task<string?> AssignFundValueAsync(int recordId, int parentId)
        {
            var value = await _context.FundValueHistories.FirstOrDefaultAsync(v => v.Id == recordId);
            var fund = await _context.Funds.FirstOrDefaultAsync(f => f.Id == parentId);
            if (value == null || fund == null)
            {
                return "El registro o el fondo ya no existen.";
            }

            value.FundId = fund.Id;
            value.FundName = fund.Name;
            await _context.SaveChangesAsync();
            return null;
        }

        private async Task<string?> AssignBankOperationAsync(int recordId, int parentId)
        {
            var operation = await _context.BankOperations.FirstOrDefaultAsync(o => o.Id == recordId);
            var account = await _context.BankAccounts.FirstOrDefaultAsync(a => a.Id == parentId);
            if (operation == null || account == null)
            {
                return "El registro o la cuenta ya no existen.";
            }

            operation.BankAccountId = account.Id;
            operation.AccountName = account.Name;
            await _context.SaveChangesAsync();
            await _bankService.RecalculateAccountBalanceAsync(account.Id);
            return null;
        }

        private async Task<string?> AssignCompanyOperationAsync(int recordId, int parentId)
        {
            var operation = await _context.Operations.FirstOrDefaultAsync(o => o.Id == recordId);
            var company = await _context.CompanyDetails.FirstOrDefaultAsync(c => c.Id == parentId);
            if (operation == null || company == null)
            {
                return "El registro o la empresa ya no existen.";
            }

            operation.CompanyId = company.Id;
            operation.CompanyName = company.Name;
            await _context.SaveChangesAsync();
            await _companyService.RecalculateTotalInvestedAsync(company.Id);
            return null;
        }
    }
}
