# SPEC-19 · Persistencia, evolución del esquema y copias de seguridad

| | |
|---|---|
| **Categoría** | 7. Plataforma y datos |
| **Identificador** | SPEC-19 |
| **Documento** | `spec19-persistencia-esquema-y-copias-de-seguridad/spec19.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Base de datos SQLite local, migración ligera sin pérdida de datos y backups.

## 1. Descripción funcional

Garantiza que los datos del usuario se guarden en un fichero SQLite local, que la estructura de la base de datos evolucione al actualizar la app sin borrar información y que existan procedimientos de copia y reinicio.

## 2. Pantallas y rutas

- Transversal: se ejecuta al arrancar la aplicación (`MauiProgram`).
- Utilidades externas: `RecreateDatabase.ps1`, carpeta `Backups/`, proyecto `TempDbViewer`.

## 3. Reglas de negocio

- La base de datos `financeapp.db` se crea en el directorio de datos de la aplicación (`FileSystem.AppDataDirectory`) solo si no existe; **los datos persisten entre ejecuciones**.
- Al arrancar se ejecuta `EnsureCreated()` y a continuación las migraciones ligeras de `DatabaseSchemaUpgrader`, que añaden columnas o tablas si faltan: `EnsureCompanyDetailsColumns`, `EnsureCompanyDetailLivePriceColumns`, `EnsurePriceHistoryTable` (con su índice único empresa + fecha), `EnsureSalesHistoryTable` `EnsureOperationSaleColumns` (columnas nulas `SaleHistoryId` y `OriginOperationId` de `Operations` e índice) `EnsureAppSettingsTable` (tabla `AppSettings` con el logo y el país base), `EnsureCountriesTable` (tabla `Countries` con una precarga única de 14 países marcada con `CountriesSeeded`), `EnsureCompanyCountryColumn` (columna nula `CountryCode` de `CompanyDetails`) `EnsureOperationCurrencyColumn` (columna nula `CurrencyCode` de `Operations`) `EnsureBankOperationSaleColumn` (columna nula `SaleHistoryId` de `BankOperations` e índice, SPEC-02-04), `EnsureBankAccountOpeningBalanceColumn` (columna `OpeningBalance` de `BankAccounts`: al crearla se calcula como saldo actual menos el efecto de los movimientos, una sola vez) y `EnsurePropertyDocumentsTable` (tabla `PropertyDocuments` con los archivos adjuntos de inmuebles, con índice por `PropertyId`; la clave `AiModel` de `AppSettings` guarda el modelo de IA). Nunca borran datos.
- En una base de datos nueva se cargan **datos de ejemplo** (empresas MSFT, AAPL, KO, JNJ, PG y operaciones de muestra).
- **Copias de seguridad**: se copia el fichero `financeapp.db` de la ubicación de datos de la app (no el `bin/`) a `Backups/` con nombre `BACKUPddmmaaaa.db`; como esa carpeta está en `.gitignore`, se añaden a git con `git add -f`.
- **Reinicio**: `RecreateDatabase.ps1` elimina la base de datos para que se regenere vacía (**borra todos los datos**).
- En modo DEBUG se registra la ruta de la base de datos en el log.

## 4. Datos implicados

- Todas las tablas del `AppDbContext`: FinancialRecords, Operations, CompanyDetails, Funds, FundOperations, FundValueHistories, BankAccounts, BankOperations, SafeHavenAssets, SafeHavenOperations, Properties, PropertyOperations, PriceHistoryPoints, SalesHistory, AppSettings, Countries, ExchangeRates, MarketCompanies y PropertyDocuments.

## 5. Flujo principal

1. La app arranca y registra el `DbContext` con SQLite.
2. Se crea la base si no existe y se aplican las migraciones ligeras.
3. Los servicios acceden a los datos mediante inyección de dependencias.
4. El usuario realiza copias manuales a `Backups/` cuando lo necesita.

## 6. Componentes técnicos

- `MauiProgram.cs`, `Data/AppDbContext.cs`, `Data/DatabaseSchemaUpgrader.cs`.
- `Microsoft.EntityFrameworkCore.Sqlite`, `SQLitePCLRaw.lib.e_sqlite3` (por plataforma).
- Scripts `RecreateDatabase.ps1` y utilidad `TempDbViewer`.

## 7. Criterios de aceptación

- [ ] Al reiniciar la app los datos siguen ahí.
- [ ] Una columna nueva se añade sin perder datos.
- [ ] Un backup restaurado devuelve la app al estado de esa copia.
- [ ] `RecreateDatabase.ps1` deja la app con base de datos nueva.

## 8. Observaciones y limitaciones detectadas

- No se usan migraciones de Entity Framework, por lo que los cambios de esquema deben añadirse a mano en `DatabaseSchemaUpgrader`.
- No hay función de **exportar/importar** datos dentro de la app: es necesario para llevar los datos a un móvil.
- La ruta de la base de datos y los backups descritos son específicos de Windows sin empaquetar.
- Los datos de ejemplo se cargan al crear la base de datos, por lo que una base nueva no empieza vacía.
- **Copia para el móvil (11/12/2026, [SPEC-27-01](../spec27-mobile-app/spec27-01-android-consultation/spec27-01.md)):** `/settings` exporta la base entera a un fichero `.fabk` cifrado con contraseña (`VACUUM INTO`, AES-256 y HMAC; `DatabaseTransferService` + `DatabaseCopyFormat`). Solo en Android se importa: sustituye la base del móvil tras comprobarla y guarda antes una copia (`antes-de-importar-*.db`, las 3 últimas). La base del PC nunca se sustituye desde la app.

## 9. Features relacionadas

- [SPEC-26-01 · Noticias financieras](../spec26-news/spec26-01-financial-news/spec26-01.md) — tablas `NewsStories` (peso `decimal(18,2)`), `NewsArticles` (enlace único), `NewsStoryEntities` y `NewsStoryCompanies`, creadas con `SystemId` por `DatabaseSchemaUpgrader.EnsureNewsTables` (sin FK; en `SystemIdTables`; no importables); claves `News.LastUpdate` y `News.AiEnabled` en `AppSettings` (10/12/2026).
- [SPEC-24-01 · Panel de política monetaria](../spec24-monetary-policy/spec24-01-monetary-policy-dashboard/spec24-01.md) — tablas `MacroSeriesPoints` (valor `decimal(24,6)`, excepción documentada) y `MacroAlerts` creadas con `SystemId` por `DatabaseSchemaUpgrader.EnsureMonetaryPolicyTables` (sin FK; en `SystemIdTables`; no importables). La clave de FRED va en `SecureStorage`, nunca en la BD ni en las copias (implementada el 03/12/2026).
- [SPEC-01-13 · Listas de seguimiento en Inicio](../spec01-gestion-de-empresas/spec01-13-watchlists/spec01-13.md) — tablas `Watchlists` y `WatchlistItems` creadas con `SystemId` por `DatabaseSchemaUpgrader.EnsureWatchlistTables` (sin FK; en `SystemIdTables`).

- [SPEC-10-02 · Traspasos entre cuentas bancarias](../spec10-movimientos-bancarios-y-saldo/spec10-02-account-transfers/spec10-02.md): columna nueva `BankOperations.TransferId` (`INTEGER NULL`) con índice `IX_BankOperations_TransferId`, creada por `DatabaseSchemaUpgrader.EnsureBankOperationTransferColumn` (estado: implementada y compilada, pendiente de probar a mano).
- [SPEC-02-06 · Movimientos bancarios al comprar acciones y cobrar dividendos](../spec02-operaciones-de-acciones/spec02-06-trade-bank-movements/spec02-06.md): columna nueva `BankOperations.OperationId` (`INTEGER NULL`) con índice `IX_BankOperations_OperationId`, creada por `DatabaseSchemaUpgrader.EnsureBankOperationTradeColumn` (estado: implementada y compilada, pendiente de probar a mano).
- [SPEC-01-02 · Países y divisa](../spec01-gestion-de-empresas/spec01-02-countries-and-currency/spec01-02.md): nueva tabla `Countries` con precarga única, columnas nulas `CompanyDetails.CountryCode` y `Operations.CurrencyCode`, y las claves `BaseCountryCode` y `CountriesSeeded` en `AppSettings`, todo desde `DatabaseSchemaUpgrader` (estado: plan aprobado, pendiente de implementar).
- [SPEC-01-03 · Tipo de cambio y totales convertidos](../spec01-gestion-de-empresas/spec01-03-exchange-rate/spec01-03.md): nueva tabla `ExchangeRates` (divisa, divisa base, tipo, origen y fecha) y columnas nulas `Operations.ExchangeRate` y `Operations.ExchangeRateTo`, desde `DatabaseSchemaUpgrader` (estado: implementada, pendiente de compilar y probar a mano).
- [SPEC-01-04 · Catálogo de empresas de mercado](../spec01-gestion-de-empresas/spec01-04-market-catalog/spec01-04.md): nueva tabla `MarketCompanies` (ticker, nombre, país del mercado e índices) cargada y actualizada al arrancar por `EnsureMarketCatalogTable` según la clave `MarketCatalogVersion` de `AppSettings`, sin tocar los datos del usuario (estado: implementada, pendiente de compilar y probar a mano).
- [SPEC-14-01 · Documentos adjuntos de inmuebles y lectura con IA](../spec14-gestion-de-inmuebles/spec14-01-property-documents/spec14-01.md): nueva tabla `PropertyDocuments` (archivos adjuntos de inmuebles como binario, con sus datos leídos) y la clave `AiModel` en `AppSettings`, desde `DatabaseSchemaUpgrader`; la clave de API de Claude no va en la base de datos (estado: implementada, pendiente de compilar y probar a mano).
- [SPEC-17-01 · Módulo Histórico y capturas mensuales del patrimonio](../spec17-patrimonio-global-y-distribucion/spec17-01-wealth-snapshots/spec17-01.md): nueva tabla `WealthSnapshots` (una fila por año y mes, índice único) creada por `EnsureWealthSnapshotsTable` desde `DatabaseSchemaUpgrader`, sin tocar los datos existentes (estado: implementada, pendiente de compilar y probar a mano).
- [SPEC-17-02 · Informe fiscal anual para la Renta](../spec17-patrimonio-global-y-distribucion/spec17-02-tax-report/spec17-02.md): columnas nulas `Operations.WithholdingOrigin`, `Operations.WithholdingSpain`, `BankOperations.WithholdingSpain`, `FundOperations.TaxableGain`, `FundOperations.WithholdingSpain` y `SafeHavenOperations.TaxableGain`, añadidas por `EnsureTaxColumns` (estado: plan aprobado, pendiente de implementar después de SPEC-17-01).
- [SPEC-05-02 · Histórico completo y temporalidades del gráfico](../spec05-grafico-de-cotizacion/spec05-02-chart-timeframes/spec05-02.md): sin cambios de esquema; la caché `PriceHistoryPoints` pasa de 5 años al máximo disponible y un indicador por empresa en `AppSettings` marca las cachés ya completadas.
- [SPEC-05-03 · Volumen, colores y marcas del gráfico](../spec05-grafico-de-cotizacion/spec05-03-chart-volume-and-marks/spec05-03.md): nueva tabla `ChartMarks` (empresa o global, fecha, descripción, activa y fechas de creación y modificación) creada con `CREATE TABLE IF NOT EXISTS`; nueva clave `CompanyChart.ShowMarks` en `AppSettings`.
- [SPEC-05-03 · Dibujo de líneas sobre el gráfico (cambio 15/11/2026)](../spec05-grafico-de-cotizacion/spec05-03-chart-volume-and-marks/spec05-03.md): nueva tabla `ChartDrawings` (líneas horizontal, vertical y de tendencia por empresa, con `SystemId`; sin claves foráneas), creada con `DatabaseSchemaUpgrader.EnsureChartDrawingsTable` y añadida a `SystemIdTables`; nueva clave `CompanyChart.ShowDrawings` en `AppSettings`.
- [SPEC-05-03 · Modo Rango (cambio 29/11/2026)](../spec05-grafico-de-cotizacion/spec05-03-chart-volume-and-marks/spec05-03.md): columna nueva `ChartDrawings.ChannelOffset` (`decimal(18,4)`, vacía = línea sola), añadida con `DatabaseSchemaUpgrader.EnsureChartDrawingChannelColumn` (`PRAGMA table_info`) y también en el `CREATE TABLE` de `EnsureChartDrawingsTable`.
- [SPEC-21-01 · Calendario de dividendos](../spec21-dividend-calendar/spec21-01-dividend-calendar/spec21-01.md): tabla nueva `DividendPayments` y columna `CompanyDetails.NextDividendDate`, creadas con `DatabaseSchemaUpgrader` (estado: implementada y compilada, pendiente de probar a mano).
- [SPEC-05-04 · Comparación de dos gráficos (empresas e índices)](../spec05-grafico-de-cotizacion/spec05-04-chart-comparison/spec05-04.md): tablas nuevas `BenchmarkIndices` (nombre y símbolo de Yahoo, índice único `Symbol`) y `BenchmarkPricePoints` (histórico diario de cada índice, índice único (BenchmarkIndexId, Date), sin clave foránea), creadas con `DatabaseSchemaUpgrader.EnsureBenchmarkTables` y `CREATE TABLE IF NOT EXISTS`; clave nueva `BenchmarkHistory.Complete.{id}` en `AppSettings`. Probado sobre una copia: las demás tablas no cambian (estado: implementada y compilada, pendiente de probar a mano).
- [SPEC-01-09 · Filtro por periodo e histórico de tipos de cambio](../spec01-gestion-de-empresas/spec01-09-period-summary/spec01-09.md): tablas nuevas `CurrencyPairs` (divisa, divisa base y símbolo de Yahoo; índice único divisa + base) y `CurrencyRatePoints` (cierre diario por par, `decimal(18,6)`, índice único par + fecha, sin clave foránea), con `DatabaseSchemaUpgrader.EnsureCurrencyHistoryTables`; clave `CurrencyHistory.Complete.{id}` en `AppSettings`. Probado sobre una copia (estado: implementada y compilada, pendiente de probar a mano).
- [SPEC-02-08 · Número de acciones con decimales](../spec02-operaciones-de-acciones/spec02-08-fractional-shares/spec02-08.md): `NumberOfShares` pasa a `decimal(18,2)` en el modelo. Las columnas existentes (`INTEGER` en `Operations`, `CompanyDetails`, `SalesHistory` y `DividendPayments`) **no se reconstruyen**: SQLite tiene tipado dinámico y guarda 3,45 como real y los enteros como estaban (comprobado sobre una copia). Las tablas nuevas se crean con `decimal(18,2)`.

> **SPEC-17-03 (25/10/2026):** tablas `DailyPortfolioSnapshots` (índice único `Date`) y `DailyCompanySnapshots` (índice único `Date` + `CompanyId`) con `DatabaseSchemaUpgrader.EnsureDailySnapshotTables`. Son datos derivados: se pueden borrar y se regeneran. `AppDbContext.SaveChanges` escribe la clave `DailySnapshots.DirtyFrom` de `AppSettings` cuando cambia algo que mueve el patrimonio.

> **SPEC-20-03 (08/11/2026):** esta lista tiene botones con símbolo para exportar a `.xlsx` e importar filas nuevas desde Excel. Reglas en [spec20-03.md](../spec20-navegacion-y-patron-de-interfaz/spec20-03-list-excel-exchange/spec20-03.md).

> **[SPEC-19-01](spec19-01-record-identity/spec19-01.md) (08 y 09/11/2026):** `DatabaseSchemaUpgrader.EnsureRecordIdentity` añade `SystemId` (índice único `IX_{tabla}_SystemId`) a las 31 tablas y los enlaces `SafeHavenOperations.AssetId`, `PropertyOperations.PropertyId`, `FundOperations.FundId`, `FundValueHistories.FundId`, `BankOperations.BankAccountId`, `BudgetLines.BankAccountId`, `Operations.CompanyId` y `SalesHistory.CompanyId`. La cuenta por defecto de los presupuestos pasa de `Budgets.DefaultAccountName` a `Budgets.DefaultAccountId` en el paso de Banco (la clave antigua se conserva sin uso). Cada paso corre una vez (claves `RecordIdentity.*` de `AppSettings`) y, si hay pasos pendientes, guarda antes una copia en `import-backups`. Debe ir tras crear todas las tablas. Probado sobre una copia: ningún otro dato cambia.

> **SPEC-22-02 (08/11/2026):** columna `ImportedAt` en `Budgets` y `BudgetLines` con `EnsureImportedAtColumns`, que debe ejecutarse después de `EnsureBudgetTables`. Probado sobre una copia. [spec22-02.md](../spec22-personal-budget/spec22-02-budget-excel-exchange/spec22-02.md)

> **SPEC-22-01 (08/11/2026):** tablas `Budgets`, `BudgetLines` y `BudgetGeneratedMovements` (índice único `SeriesKey` + `PeriodStart`), sin claves foráneas, con `DatabaseSchemaUpgrader.EnsureBudgetTables`. Claves `Budgets.*` y `Modules.Budgets.Enabled` en `AppSettings`. Probado sobre una copia: las demás tablas no cambian.

> **SPEC-20-04 (08/11/2026):** `DatabaseSchemaUpgrader.EnsureImportedAtColumns` añade la columna `ImportedAt` (fecha de la importación desde Excel; vacía = alta manual) a las 15 tablas importables. La rellena `AppDbContext.SaveChanges` mientras `ImportTimestamp` tiene valor.

> **[SPEC-19-02](spec19-02-environments/spec19-02.md) (09/11/2026, plan aprobado, pendiente de implementar):** la app publicada (Release en Windows) usará su propia base de datos en `Documents\FINANCEAPP-Produccion\Data`, que nace como copia consistente de la de Desarrollo (`AppDataDirectory`), con copias automáticas diarias y antes de actualizar, y la de Visual Studio mostrará una franja «DESARROLLO». Cambia la regla «la base se crea en `FileSystem.AppDataDirectory`» y la de las copias de seguridad.

> **SPEC-19-02 (09/11/2026): entornos.** En Windows, Release es **Producción** (`Documents\FINANCEAPP-Produccion`, base propia con copia diaria y previa a actualizar) y Debug es **Desarrollo** (la ruta de siempre, con franja naranja). Producción nace como copia consistente de Desarrollo en su primer arranque. Ver [spec19-02.md](spec19-02-environments/spec19-02.md).
