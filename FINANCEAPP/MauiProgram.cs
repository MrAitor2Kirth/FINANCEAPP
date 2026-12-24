using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using FINANCEAPP.Data;
using FINANCEAPP.Services;

using System;
using System.IO;











































































































































namespace FINANCEAPP
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                });

            builder.Services.AddMauiBlazorWebView();

#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
            builder.Logging.AddDebug();
#endif

            // Configuración de la ruta de la base de datos SQLite
            // SPEC-19-02: Producción (Release en Windows) y Desarrollo (Debug) usan bases distintas
            var dbPath = AppEnvironment.DatabasePath;

            // Producción: prepara la carpeta y las copias de seguridad ANTES de que nadie abra la base de datos.
            // Si algo falla, se enseña el motivo y se cierra sin crear ni tocar ninguna base.
            var buildId = typeof(MauiProgram).Assembly.ManifestModule.ModuleVersionId.ToString();
            if (AppEnvironment.IsProduction)
            {
                try
                {
                    AppEnvironment.StartupNotice = EnvironmentBootstrap.Run(AppEnvironment.RootFolder, AppEnvironment.DevDatabasePath, buildId);
                }
                catch (EnvironmentBootstrapException ex)
                {
                    AppEnvironment.ShowFatalAndExit(ex.Message);
                }
            }

            // Registro de Entity Framework Core con SQLite
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite($"Data Source={dbPath}"));

            // Registro de servicios con inyección de dependencias
            builder.Services.AddScoped<IFinancialService, FinancialService>();
            builder.Services.AddScoped<IOperationService, OperationService>();
            builder.Services.AddScoped<ICompanyService, CompanyService>();
            builder.Services.AddScoped<IFundService, FundService>();
            builder.Services.AddScoped<IBankService, BankService>();
            builder.Services.AddScoped<ISafeHavenService, SafeHavenService>();
            builder.Services.AddScoped<IPropertyService, PropertyService>();
            builder.Services.AddScoped<IDashboardService, DashboardService>();
            builder.Services.AddHttpClient<IStockPriceService, StockPriceService>();
            builder.Services.AddScoped<IPriceHistoryService, PriceHistoryService>();
            builder.Services.AddScoped<ISaleHistoryService, SaleHistoryService>();
            builder.Services.AddScoped<IAppSettingsService, AppSettingsService>();
            builder.Services.AddScoped<IModuleService, ModuleService>();
            builder.Services.AddScoped<IExcelFileService, ExcelFileService>();
            builder.Services.AddScoped<IListExcelExportService, ListExcelExportService>();
            builder.Services.AddScoped<IListExcelImportService, ListExcelImportService>();
            builder.Services.AddScoped<ICountryService, CountryService>();
            builder.Services.AddScoped<IMarketCatalogService, MarketCatalogService>();
            builder.Services.AddScoped<IExchangeRateService, ExchangeRateService>();
            builder.Services.AddScoped<IPropertyDocumentService, PropertyDocumentService>();
            builder.Services.AddScoped<IClaudeApiKeyStore, ClaudeApiKeyStore>();
            builder.Services.AddScoped<IWealthSnapshotService, WealthSnapshotService>();
            // Capturas de datos de cotización de la sección Análisis (SPEC-25-01)
            builder.Services.AddScoped<IPriceDatasetService, PriceDatasetService>();
            builder.Services.AddScoped<IChartPatternService, ChartPatternService>();
            builder.Services.AddScoped<IChartMarkService, ChartMarkService>();
            builder.Services.AddScoped<IChartDrawingService, ChartDrawingService>();
            builder.Services.AddScoped<IDividendService, DividendService>();
            builder.Services.AddScoped<IBenchmarkIndexService, BenchmarkIndexService>();
            builder.Services.AddScoped<ICurrencyHistoryService, CurrencyHistoryService>();
            builder.Services.AddScoped<IPortfolioPeriodService, PortfolioPeriodService>();
            builder.Services.AddScoped<IBudgetService, BudgetService>();
            builder.Services.AddScoped<IWatchlistService, WatchlistService>();
            // Política monetaria (SPEC-24-01): clave de FRED en SecureStorage y puerta compartida de los bloques de Inicio
            builder.Services.AddScoped<IFredApiKeyStore, FredApiKeyStore>();
            builder.Services.AddScoped<DbAccessGate>();
            // Vista recordada de cada pantalla mientras la app está abierta (SPEC-27-01, RF-21)
            builder.Services.AddSingleton<IViewStateService, ViewStateService>();
            builder.Services.AddScoped<IDatabaseTransferService, DatabaseTransferService>();
            builder.Services.AddHttpClient<IMonetaryPolicyService, MonetaryPolicyService>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
            });
            // Noticias financieras (SPEC-26-01): descarga de RSS y puntuación opcional con IA
            builder.Services.AddHttpClient<INewsService, NewsService>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
            });
            builder.Services.AddHttpClient<INewsAiScorer, NewsAiScorer>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(90);
            });
            builder.Services.AddHttpClient<INewsTranslator, NewsTranslator>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
            });
            builder.Services.AddScoped<IRecordLinkService, RecordLinkService>();
            // Capturas diarias de la cartera y JSON para IA local (SPEC-17-03)
            builder.Services.AddScoped<IDailySnapshotService, DailySnapshotService>();
            builder.Services.AddScoped<IAiPortfolioExportService, AiPortfolioExportService>();
            builder.Services.AddHttpClient<IClaudeDocumentReader, ClaudeDocumentReader>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(60);
            });

            var app = builder.Build();

            // Inicialización de la base de datos
            // Solo crear si no existe; los datos persisten entre ejecuciones
            using (var scope = app.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                context.Database.EnsureCreated();

                // Migración ligera y segura: añade columnas nuevas si faltan, sin recrear ni borrar datos.
                DatabaseSchemaUpgrader.EnsureCompanyDetailsColumns(context);
                DatabaseSchemaUpgrader.EnsureCompanyDetailLivePriceColumns(context);
                DatabaseSchemaUpgrader.EnsurePriceHistoryTable(context);
                DatabaseSchemaUpgrader.EnsureSalesHistoryTable(context);
                DatabaseSchemaUpgrader.EnsureOperationSaleColumns(context);
                DatabaseSchemaUpgrader.EnsureAppSettingsTable(context);
                DatabaseSchemaUpgrader.EnsureCountriesTable(context);
                DatabaseSchemaUpgrader.EnsureCompanyCountryColumn(context);
                DatabaseSchemaUpgrader.EnsureOperationCurrencyColumn(context);
                DatabaseSchemaUpgrader.EnsureExchangeRatesTable(context);
                DatabaseSchemaUpgrader.EnsureOperationExchangeRateColumns(context);
                DatabaseSchemaUpgrader.EnsureMarketCatalogTable(context);
                DatabaseSchemaUpgrader.EnsurePropertyDocumentsTable(context);
                DatabaseSchemaUpgrader.EnsureWealthSnapshotsTable(context);
                DatabaseSchemaUpgrader.EnsureBankAccountOpeningBalanceColumn(context);
                DatabaseSchemaUpgrader.EnsureBankOperationSaleColumn(context);
                DatabaseSchemaUpgrader.EnsureBankOperationTradeColumn(context);
                DatabaseSchemaUpgrader.EnsureBankOperationTransferColumn(context);
                DatabaseSchemaUpgrader.EnsureChartMarksTable(context);
                DatabaseSchemaUpgrader.EnsureChartDrawingsTable(context);
                DatabaseSchemaUpgrader.EnsureChartDrawingChannelColumn(context);
                DatabaseSchemaUpgrader.EnsureWatchlistTables(context);
                DatabaseSchemaUpgrader.EnsureMonetaryPolicyTables(context);
                DatabaseSchemaUpgrader.EnsureNewsTables(context);
                DatabaseSchemaUpgrader.EnsureDividendPaymentsTable(context);
                DatabaseSchemaUpgrader.EnsureCompanyNextDividendDateColumn(context);
                DatabaseSchemaUpgrader.EnsureBenchmarkTables(context);
                DatabaseSchemaUpgrader.EnsureCurrencyHistoryTables(context);
                DatabaseSchemaUpgrader.EnsureDailySnapshotTables(context);
                DatabaseSchemaUpgrader.EnsureBudgetTables(context);
                DatabaseSchemaUpgrader.EnsureChartPatternTables(context);
                DatabaseSchemaUpgrader.EnsureImportedAtColumns(context);

                // SystemId y enlaces por Id (SPEC-19-01): tras crear todas las tablas y antes de leer entidades con EF
                DatabaseSchemaUpgrader.EnsureRecordIdentity(context, AppEnvironment.ImportBackupsFolder);

                // Corrige inmuebles antiguos guardados con total invertido 0 (no tocaba el patrimonio)
                DatabaseSchemaUpgrader.RepairPropertyTotals(context);

                // Reabre compras que quedaron cerradas por una venta ya deshecha (y recalcula sus empresas).
                // Task.Run evita bloquear el hilo principal esperando a sí mismo.
                var operationService = scope.ServiceProvider.GetRequiredService<FINANCEAPP.Services.IOperationService>();
                Task.Run(() => operationService.RepairOrphanSaleLinksAsync()).GetAwaiter().GetResult();

                // Devuelve a Pendiente las líneas de dividendo cobradas cuya operación ya no existe (SPEC-21-01, RF-4)
                var dividendService = scope.ServiceProvider.GetRequiredService<FINANCEAPP.Services.IDividendService>();
                Task.Run(() => dividendService.RepairOrphanLinksAsync()).GetAwaiter().GetResult();

                // Borra copias temporales de documentos abiertos en sesiones anteriores
                PropertyDocumentService.CleanTempFiles();

                // Presupuestos (SPEC-22-01, RF-10): con Automático activado genera los movimientos pendientes.
                // Antes de las capturas diarias para que las incluyan; si falla, la app arranca igual.
                // En Android no: la copia del PC quedaría cambiada nada más importarla; allí solo con el botón (SPEC-27-01, RF-7).
                if (!AppPlatform.IsAndroid)
                try
                {
                    var budgetService = scope.ServiceProvider.GetRequiredService<FINANCEAPP.Services.IBudgetService>();
                    Task.Run(() => budgetService.GenerateIfAutomaticAsync()).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error al generar los movimientos del presupuesto: {ex.Message}");
                }

                // Capturas diarias (SPEC-17-03): rehace los días pendientes y hoy, y escribe el JSON para la IA.
                // Sin descargas y en memoria; si falla, la app arranca igual y la marca queda para el siguiente intento.
                try
                {
                    var dailySnapshots = scope.ServiceProvider.GetRequiredService<FINANCEAPP.Services.IDailySnapshotService>();
                    Task.Run(() => dailySnapshots.RefreshAsync()).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error al calcular las capturas diarias: {ex.Message}");
                }

                // Producción: anota la compilación que ha abierto la base (para la copia previa a actualizar)
                if (AppEnvironment.IsProduction)
                {
                    EnvironmentBootstrap.MarkBuildOpened(AppEnvironment.RootFolder, buildId);
                }

#if DEBUG
                var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();
                logger.LogInformation($"Base de datos inicializada en: {dbPath}");
#endif
            }

            return app;
        }
    }
}
