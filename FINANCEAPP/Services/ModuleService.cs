using Microsoft.EntityFrameworkCore;
using FINANCEAPP.Data;
using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IModuleService"/> sobre la tabla AppSettings
    /// (clave «Modules.{Módulo}.Enabled»; sin fila = activo). Mantiene el estado en memoria.
    /// </summary>
    public class ModuleService : IModuleService
    {
        private static readonly (AppModule Module, string Name, string Description)[] Definitions =
        {
            (AppModule.Companies, "Empresas", "Acciones, operaciones, histórico de ventas, dividendos, marcas, índices y catálogo de mercado."),
            (AppModule.Funds, "Fondos de inversión", "Fondos, aportaciones, reembolsos e historial de valores."),
            (AppModule.SafeHaven, "Activos refugio", "Oro, plata y otros activos refugio con sus compras y ventas."),
            (AppModule.Properties, "Inmuebles", "Propiedades, ingresos, gastos, documentos y ventas."),
            (AppModule.Bank, "Banco", "Cuentas bancarias, movimientos y traspasos. Sin Banco, las compras, ventas y dividendos de Empresas no crean movimientos."),
            (AppModule.History, "Histórico", "Capturas del patrimonio, capturas diarias y JSON para IA local."),
            (AppModule.Budgets, "Presupuestos", "Presupuestos anuales de ingresos y gastos personales y generación de sus movimientos bancarios."),
            (AppModule.MonetaryPolicy, "Política monetaria", "Balance y tipos de la Fed, el BCE y el Banco de Japón, M2 y prima de riesgo de España, con avisos en Inicio."),
            (AppModule.Datasets, "Capturas de datos", "Datos de cotización de una empresa por fechas o recortados del gráfico, con su volatilidad y su imagen, para usarlos con una IA."),
            (AppModule.News, "Noticias", "Las 20 noticias más relevantes de cada día de gestoras, bancos centrales y prensa económica, sin duplicados, y las de cada empresa."),
            (AppModule.Patterns, "Patrones", "Formas del gráfico guardadas desde las capturas que se buscan en tus empresas y listas, con señales simuladas para medir si aciertan.")
        };

        // Prefijos de ruta de cada módulo (coincidencia por segmento completo)
        private static readonly (string Prefix, AppModule Module)[] Routes =
        {
            ("/companies", AppModule.Companies),
            ("/operations", AppModule.Companies),
            ("/sales-history", AppModule.Companies),
            ("/dividends", AppModule.Companies),
            ("/marks", AppModule.Companies),
            ("/indices", AppModule.Companies),
            ("/watchlists", AppModule.Companies),
            ("/tracking", AppModule.Companies),
            ("/settings/market-catalog", AppModule.Companies),
            ("/fondos", AppModule.Funds),
            ("/activos-refugio", AppModule.SafeHaven),
            ("/inmuebles", AppModule.Properties),
            ("/banco", AppModule.Bank),
            ("/history", AppModule.History),
            ("/budgets", AppModule.Budgets),
            ("/macro", AppModule.MonetaryPolicy),
            ("/datasets", AppModule.Datasets),
            ("/news", AppModule.News),
            ("/patterns", AppModule.Patterns)
        };

        private readonly AppDbContext _context;
        private readonly Dictionary<AppModule, bool> _cache = new();
        private bool _loaded;

        public ModuleService(AppDbContext context)
        {
            _context = context;
        }

        public event Action? ModulesChanged;

        private static string KeyOf(AppModule module) => $"Modules.{module}.Enabled";

        public async Task EnsureLoadedAsync()
        {
            if (_loaded)
            {
                return;
            }

            try
            {
                var keys = Definitions.Select(d => KeyOf(d.Module)).ToList();
                var rows = await _context.AppSettings
                    .AsNoTracking()
                    .Where(s => keys.Contains(s.Key))
                    .Select(s => new { s.Key, s.TextValue })
                    .ToListAsync();
                foreach (var def in Definitions)
                {
                    var row = rows.FirstOrDefault(r => r.Key == KeyOf(def.Module));
                    _cache[def.Module] = row?.TextValue != "false";
                }
                _loaded = true;
            }
            catch (Exception ex)
            {
                // Ante un fallo de lectura, todo activo y se reintenta en la siguiente consulta
                Console.WriteLine($"Error al leer los módulos activos: {ex.Message}");
                foreach (var def in Definitions)
                {
                    _cache[def.Module] = true;
                }
            }
        }

        public async Task<bool> IsEnabledAsync(AppModule module)
        {
            await EnsureLoadedAsync();
            return IsEnabled(module);
        }

        public bool IsEnabled(AppModule module) => IsAvailable(module) && (!_cache.TryGetValue(module, out var enabled) || enabled);

        // En Android, «Capturas de datos» escribiría ficheros en una carpeta interna que el usuario no puede abrir:
        // no existe allí (SPEC-27-01, RF-7). Sin menú, con la ruta bloqueada y fuera de la tarjeta «Módulos».
        public bool IsAvailable(AppModule module) => !(AppPlatform.IsAndroid && module == AppModule.Datasets);

        public async Task<List<ModuleInfo>> GetAllAsync()
        {
            await EnsureLoadedAsync();
            return Definitions.Where(d => IsAvailable(d.Module)).Select(d => new ModuleInfo
            {
                Module = d.Module,
                Name = d.Name,
                Description = d.Description,
                Enabled = IsEnabled(d.Module)
            }).ToList();
        }

        public async Task<AppSettingResult> SetEnabledAsync(AppModule module, bool enabled)
        {
            try
            {
                await EnsureLoadedAsync();
                var key = KeyOf(module);
                var row = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
                if (row == null)
                {
                    _context.AppSettings.Add(new AppSetting { Key = key, TextValue = enabled ? "true" : "false", UpdatedAt = DateTime.Now });
                }
                else
                {
                    row.TextValue = enabled ? "true" : "false";
                    row.UpdatedAt = DateTime.Now;
                }
                await _context.SaveChangesAsync();
                _cache[module] = enabled;
                ModulesChanged?.Invoke();
                return AppSettingResult.Ok();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al guardar el módulo {module}: {ex.Message}");
                _context.ChangeTracker.Clear();
                return AppSettingResult.Fail("No se pudo guardar el estado del módulo.");
            }
        }

        public AppModule? GetModuleForPath(string path)
        {
            var clean = (path ?? string.Empty).Split('?', '#')[0].TrimEnd('/').ToLowerInvariant();
            foreach (var (prefix, module) in Routes)
            {
                if (clean == prefix || clean.StartsWith(prefix + "/", StringComparison.Ordinal))
                {
                    return module;
                }
            }
            return null;
        }

        public string GetName(AppModule module) => Definitions.First(d => d.Module == module).Name;
    }
}
