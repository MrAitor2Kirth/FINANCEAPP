using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FINANCEAPP.Data
{
    /// <summary>
    /// Utilidad para aplicar cambios de esquema ligeros (nuevas columnas) sin recrear
    /// ni borrar la base de datos existente. EnsureCreated() no actualiza el esquema
    /// de una base de datos ya existente, por lo que este componente cubre ese hueco
    /// para evitar pérdida de datos al añadir nuevas propiedades a las entidades.
    /// </summary>
    public static class DatabaseSchemaUpgrader
    {
        /// <summary>
        /// Verifica que la tabla CompanyDetails tenga las columnas TotalDividends,
        /// PlusvaliaReturnPercent y DividendPlusvaliaReturnPercent. Si faltan, las añade
        /// con valor por defecto 0, sin afectar al resto de los datos existentes.
        /// </summary>
        public static void EnsureCompanyDetailsColumns(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "CompanyDetails");

                AddColumnIfMissing(connection, existingColumns, "CompanyDetails", "TotalDividends", "decimal(18,2) NOT NULL DEFAULT 0");
                AddColumnIfMissing(connection, existingColumns, "CompanyDetails", "PlusvaliaReturnPercent", "decimal(18,2) NOT NULL DEFAULT 0");
                AddColumnIfMissing(connection, existingColumns, "CompanyDetails", "DividendPlusvaliaReturnPercent", "decimal(18,2) NOT NULL DEFAULT 0");
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Verifica que la tabla CompanyDetails tenga las columnas LivePrice y LivePriceUpdatedAt.
        /// </summary>
        public static void EnsureCompanyDetailLivePriceColumns(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "CompanyDetails");

                AddColumnIfMissing(connection, existingColumns, "CompanyDetails", "LivePrice", "decimal(18,2) NULL");
                AddColumnIfMissing(connection, existingColumns, "CompanyDetails", "LivePriceUpdatedAt", "TEXT NULL");
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla PriceHistoryPoints si no existe todavía (para bases de datos
        /// creadas antes de introducir la caché de histórico de cotización).
        /// </summary>
        public static void EnsurePriceHistoryTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""PriceHistoryPoints"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PriceHistoryPoints"" PRIMARY KEY AUTOINCREMENT,
                        ""CompanyId"" INTEGER NOT NULL,
                        ""Date"" TEXT NOT NULL,
                        ""Open"" decimal(18,4) NOT NULL,
                        ""High"" decimal(18,4) NOT NULL,
                        ""Low"" decimal(18,4) NOT NULL,
                        ""Close"" decimal(18,4) NOT NULL,
                        ""Volume"" INTEGER NOT NULL,
                        ""FetchedAt"" TEXT NOT NULL,
                        CONSTRAINT ""FK_PriceHistoryPoints_CompanyDetails_CompanyId"" FOREIGN KEY (""CompanyId"") REFERENCES ""CompanyDetails"" (""Id"") ON DELETE CASCADE
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PriceHistoryPoints_CompanyId_Date"" ON ""PriceHistoryPoints"" (""CompanyId"", ""Date"");
                ";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla SalesHistory si no existe todavía (histórico de ventas de acciones).
        /// No modifica ni borra datos existentes.
        /// </summary>
        public static void EnsureSalesHistoryTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""SalesHistory"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_SalesHistory"" PRIMARY KEY AUTOINCREMENT,
                        ""OperationId"" INTEGER NOT NULL,
                        ""CompanyName"" TEXT NOT NULL,
                        ""Ticker"" TEXT NOT NULL,
                        ""SaleDate"" TEXT NOT NULL,
                        ""NumberOfShares"" decimal(18,2) NOT NULL,
                        ""AverageBuyPrice"" decimal(18,4) NOT NULL,
                        ""SellPrice"" decimal(18,2) NOT NULL,
                        ""Amount"" decimal(18,2) NOT NULL,
                        ""Commission"" decimal(18,2) NOT NULL,
                        ""Profit"" decimal(18,2) NOT NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );

                    CREATE INDEX IF NOT EXISTS ""IX_SalesHistory_CompanyName"" ON ""SalesHistory"" (""CompanyName"");
                    CREATE INDEX IF NOT EXISTS ""IX_SalesHistory_SaleDate"" ON ""SalesHistory"" (""SaleDate"");
                ";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Añade a la tabla Operations las columnas SaleHistoryId y OriginOperationId (nulas) y el índice
        /// de SaleHistoryId si faltan. No modifica ni borra datos existentes.
        /// </summary>
        public static void EnsureOperationSaleColumns(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "Operations");

                AddColumnIfMissing(connection, existingColumns, "Operations", "SaleHistoryId", "INTEGER NULL");
                AddColumnIfMissing(connection, existingColumns, "Operations", "OriginOperationId", "INTEGER NULL");

                using var command = connection.CreateCommand();
                command.CommandText = @"CREATE INDEX IF NOT EXISTS ""IX_Operations_SaleHistoryId"" ON ""Operations"" (""SaleHistoryId"");";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla AppSettings si no existe todavía (ajustes de la aplicación, por ahora el logo).
        /// No modifica ni borra datos existentes.
        /// </summary>
        public static void EnsureAppSettingsTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""AppSettings"" (
                        ""Key"" TEXT NOT NULL CONSTRAINT ""PK_AppSettings"" PRIMARY KEY,
                        ""TextValue"" TEXT NULL,
                        ""BinaryValue"" BLOB NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );
                ";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla Countries si no existe y, una sola vez (marca CountriesSeeded en AppSettings),
        /// la rellena con 14 países de partida y fija ES como país base. Debe ejecutarse después de
        /// EnsureAppSettingsTable. Si el usuario borra después un país sembrado, no se vuelve a crear.
        /// </summary>
        public static void EnsureCountriesTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using (var create = connection.CreateCommand())
                {
                    create.CommandText = @"
                        CREATE TABLE IF NOT EXISTS ""Countries"" (
                            ""Code"" TEXT NOT NULL CONSTRAINT ""PK_Countries"" PRIMARY KEY,
                            ""Name"" TEXT NOT NULL,
                            ""Region"" TEXT NOT NULL,
                            ""CurrencyCode"" TEXT NOT NULL,
                            ""CreatedAt"" TEXT NOT NULL,
                            ""UpdatedAt"" TEXT NOT NULL
                        );

                        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Countries_Name"" ON ""Countries"" (""Name"" COLLATE NOCASE);
                    ";
                    create.ExecuteNonQuery();
                }

                bool seeded;
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = @"SELECT COUNT(1) FROM ""AppSettings"" WHERE ""Key"" = 'CountriesSeeded';";
                    seeded = Convert.ToInt32(check.ExecuteScalar()) > 0;
                }

                if (seeded)
                {
                    return;
                }

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fffffff");
                var rows = new (string Code, string Name, string Region, string Currency)[]
                {
                    ("ES", "España", "EU", "EUR"),
                    ("DE", "Alemania", "EU", "EUR"),
                    ("FR", "Francia", "EU", "EUR"),
                    ("IT", "Italia", "EU", "EUR"),
                    ("NL", "Países Bajos", "EU", "EUR"),
                    ("PT", "Portugal", "EU", "EUR"),
                    ("IE", "Irlanda", "EU", "EUR"),
                    ("BE", "Bélgica", "EU", "EUR"),
                    ("GB", "Reino Unido", "EU", "GBP"),
                    ("CH", "Suiza", "EU", "CHF"),
                    ("US", "Estados Unidos", "AMERICA", "USD"),
                    ("CA", "Canadá", "AMERICA", "CAD"),
                    ("JP", "Japón", "ASIA", "JPY"),
                    ("BR", "Brasil", "SUDAMERICA", "BRL")
                };

                // En una BD antigua aún no existe SystemId: lo rellena después EnsureRecordIdentity (SPEC-19-01)
                var countriesHaveSystemId = GetExistingColumns(connection, "Countries").Contains("SystemId");
                var settingsHaveSystemId = GetExistingColumns(connection, "AppSettings").Contains("SystemId");

                using var transaction = connection.BeginTransaction();

                foreach (var row in rows)
                {
                    using var insert = connection.CreateCommand();
                    insert.Transaction = transaction;
                    insert.CommandText = countriesHaveSystemId
                        ? @"INSERT OR IGNORE INTO ""Countries"" (""Code"", ""Name"", ""Region"", ""CurrencyCode"", ""CreatedAt"", ""UpdatedAt"", ""SystemId"")
                                           VALUES ($code, $name, $region, $currency, $now, $now, $systemId);"
                        : @"INSERT OR IGNORE INTO ""Countries"" (""Code"", ""Name"", ""Region"", ""CurrencyCode"", ""CreatedAt"", ""UpdatedAt"")
                                           VALUES ($code, $name, $region, $currency, $now, $now);";
                    if (countriesHaveSystemId)
                    {
                        AddParameter(insert, "$systemId", NewSystemId());
                    }
                    AddParameter(insert, "$code", row.Code);
                    AddParameter(insert, "$name", row.Name);
                    AddParameter(insert, "$region", row.Region);
                    AddParameter(insert, "$currency", row.Currency);
                    AddParameter(insert, "$now", now);
                    insert.ExecuteNonQuery();
                }

                using (var mark = connection.CreateCommand())
                {
                    mark.Transaction = transaction;
                    mark.CommandText = settingsHaveSystemId
                        ? @"INSERT OR IGNORE INTO ""AppSettings"" (""Key"", ""TextValue"", ""UpdatedAt"", ""SystemId"") VALUES ('CountriesSeeded', '1', $now, $id1),
                                                                                                                         ('BaseCountryCode', 'ES', $now, $id2);"
                        : @"INSERT OR IGNORE INTO ""AppSettings"" (""Key"", ""TextValue"", ""UpdatedAt"") VALUES ('CountriesSeeded', '1', $now),
                                                                                                                         ('BaseCountryCode', 'ES', $now);";
                    if (settingsHaveSystemId)
                    {
                        AddParameter(mark, "$id1", NewSystemId());
                        AddParameter(mark, "$id2", NewSystemId());
                    }
                    AddParameter(mark, "$now", now);
                    mark.ExecuteNonQuery();
                }

                transaction.Commit();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Añade a CompanyDetails la columna CountryCode (nula) si falta. No modifica datos existentes.
        /// </summary>
        public static void EnsureCompanyCountryColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "CompanyDetails");
                AddColumnIfMissing(connection, existingColumns, "CompanyDetails", "CountryCode", "TEXT NULL");
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Añade a Operations la columna CurrencyCode (nula = EUR) si falta. No modifica datos existentes.
        /// </summary>
        public static void EnsureOperationCurrencyColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "Operations");
                AddColumnIfMissing(connection, existingColumns, "Operations", "CurrencyCode", "TEXT NULL");
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla ExchangeRates si no existe (SPEC-01-03). No toca ningún dato existente.
        /// </summary>
        public static void EnsureExchangeRatesTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""ExchangeRates"" (
                        ""CurrencyCode"" TEXT NOT NULL,
                        ""BaseCurrencyCode"" TEXT NOT NULL,
                        ""Rate"" decimal(18,6) NOT NULL,
                        ""Source"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL,
                        CONSTRAINT ""PK_ExchangeRates"" PRIMARY KEY (""CurrencyCode"", ""BaseCurrencyCode"")
                    );
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla PropertyDocuments (documentos adjuntos a inmuebles) si no existe (SPEC-14-01).
        /// No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsurePropertyDocumentsTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""PropertyDocuments"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PropertyDocuments"" PRIMARY KEY AUTOINCREMENT,
                        ""PropertyId"" INTEGER NOT NULL,
                        ""FileName"" TEXT NOT NULL,
                        ""ContentType"" TEXT NOT NULL,
                        ""SizeBytes"" INTEGER NOT NULL,
                        ""Content"" BLOB NOT NULL,
                        ""Description"" TEXT NULL,
                        ""UploadedAt"" TEXT NOT NULL,
                        ""ExtractedCompany"" TEXT NULL,
                        ""ExtractedAmount"" decimal(18,2) NULL,
                        ""ExtractedDate"" TEXT NULL,
                        ""ExtractedType"" TEXT NULL,
                        ""AiReadAt"" TEXT NULL,
                        ""PropertyOperationId"" INTEGER NULL
                    );
                ";
                create.ExecuteNonQuery();

                using var index = connection.CreateCommand();
                index.CommandText = @"CREATE INDEX IF NOT EXISTS ""IX_PropertyDocuments_PropertyId"" ON ""PropertyDocuments"" (""PropertyId"");";
                index.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla DividendPayments (calendario de dividendos, SPEC-21-01) y sus índices si no existen.
        /// No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureDividendPaymentsTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""DividendPayments"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DividendPayments"" PRIMARY KEY AUTOINCREMENT,
                        ""CompanyId"" INTEGER NOT NULL,
                        ""PaymentDate"" TEXT NOT NULL,
                        ""ExDividendDate"" TEXT NULL,
                        ""AmountPerShare"" decimal(18,4) NULL,
                        ""NumberOfShares"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DividendPercent"" decimal(18,2) NULL,
                        ""Status"" TEXT NOT NULL DEFAULT 'Pendiente',
                        ""OperationId"" INTEGER NULL,
                        ""Source"" TEXT NOT NULL DEFAULT 'Manual',
                        ""Notes"" TEXT NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );
                ";
                create.ExecuteNonQuery();

                using var indexes = connection.CreateCommand();
                indexes.CommandText = @"
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_DividendPayments_CompanyId_PaymentDate"" ON ""DividendPayments"" (""CompanyId"", ""PaymentDate"");
                    CREATE INDEX IF NOT EXISTS ""IX_DividendPayments_OperationId"" ON ""DividendPayments"" (""OperationId"");
                ";
                indexes.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Añade la columna nula NextDividendDate a CompanyDetails si falta (SPEC-21-01). Las empresas existentes se quedan sin fecha.
        /// </summary>
        public static void EnsureCompanyNextDividendDateColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "CompanyDetails");
                AddColumnIfMissing(connection, existingColumns, "CompanyDetails", "NextDividendDate", "TEXT NULL");
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla ChartMarks (marcas del gráfico de cotización, SPEC-05-03) y su índice si no existen.
        /// CompanyId nulo = marca global. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureChartMarksTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""ChartMarks"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ChartMarks"" PRIMARY KEY AUTOINCREMENT,
                        ""CompanyId"" INTEGER NULL,
                        ""Date"" TEXT NOT NULL,
                        ""Description"" TEXT NOT NULL,
                        ""IsActive"" INTEGER NOT NULL DEFAULT 1,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );
                ";
                create.ExecuteNonQuery();

                using var index = connection.CreateCommand();
                index.CommandText = @"CREATE INDEX IF NOT EXISTS ""IX_ChartMarks_CompanyId_Date"" ON ""ChartMarks"" (""CompanyId"", ""Date"");";
                index.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla ChartDrawings (líneas dibujadas sobre el gráfico de cotización, SPEC-05-03, RF-19) y sus índices
        /// si no existen. La tabla nace con SystemId (SPEC-19-01): el paso de identidad ya pudo haberse ejecutado y no
        /// volvería a añadirlo. Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureChartDrawingsTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""ChartDrawings"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ChartDrawings"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""CompanyId"" INTEGER NOT NULL,
                        ""Kind"" TEXT NOT NULL,
                        ""Date1"" TEXT NULL,
                        ""Price1"" decimal(18,4) NULL,
                        ""Date2"" TEXT NULL,
                        ""Price2"" decimal(18,4) NULL,
                        ""ChannelOffset"" decimal(18,4) NULL,
                        ""ExtendRight"" INTEGER NOT NULL DEFAULT 0,
                        ""Color"" TEXT NOT NULL,
                        ""Width"" INTEGER NOT NULL DEFAULT 2,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );

                    CREATE INDEX IF NOT EXISTS ""IX_ChartDrawings_CompanyId"" ON ""ChartDrawings"" (""CompanyId"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ChartDrawings_SystemId"" ON ""ChartDrawings"" (""SystemId"");
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Añade la columna ChartDrawings.ChannelOffset (rango con línea paralela, SPEC-05-03, RF-26) si falta. Vacía =
        /// línea sola, así que los dibujos que ya existen no cambian. No toca ninguna otra columna ni dato.
        /// </summary>
        public static void EnsureChartDrawingChannelColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                AddColumnIfMissing(connection, GetExistingColumns(connection, "ChartDrawings"), "ChartDrawings", "ChannelOffset", "decimal(18,4) NULL");
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas Watchlists y WatchlistItems (listas de seguimiento, SPEC-01-13) y sus índices si no existen.
        /// Nacen con SystemId (SPEC-19-01), como ChartDrawings: el paso de identidad ya pudo haberse ejecutado.
        /// Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureWatchlistTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""Watchlists"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Watchlists"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""Name"" TEXT NOT NULL,
                        ""ShowOnHome"" INTEGER NOT NULL DEFAULT 1,
                        ""SortOrder"" INTEGER NOT NULL DEFAULT 0,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Watchlists_SystemId"" ON ""Watchlists"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""WatchlistItems"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WatchlistItems"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""WatchlistId"" INTEGER NOT NULL,
                        ""Symbol"" TEXT NOT NULL,
                        ""DisplayName"" TEXT NULL,
                        ""SortOrder"" INTEGER NOT NULL DEFAULT 0,
                        ""TargetPrice"" decimal(18,4) NULL,
                        ""TargetDirection"" TEXT NULL,
                        ""ResolvedSymbol"" TEXT NULL,
                        ""LastPrice"" decimal(18,4) NULL,
                        ""PreviousClose"" decimal(18,4) NULL,
                        ""QuoteCurrency"" TEXT NULL,
                        ""PriceTime"" TEXT NULL,
                        ""LastAttemptAt"" TEXT NULL,
                        ""LastError"" TEXT NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );

                    CREATE INDEX IF NOT EXISTS ""IX_WatchlistItems_WatchlistId"" ON ""WatchlistItems"" (""WatchlistId"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WatchlistItems_WatchlistId_Symbol"" ON ""WatchlistItems"" (""WatchlistId"", ""Symbol"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WatchlistItems_SystemId"" ON ""WatchlistItems"" (""SystemId"");
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas MacroSeriesPoints y MacroAlerts (política monetaria, SPEC-24-01) con SystemId desde su creación
        /// y sus índices únicos, si no existen. Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureMonetaryPolicyTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""MacroSeriesPoints"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MacroSeriesPoints"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""IndicatorKey"" TEXT NOT NULL,
                        ""Date"" TEXT NOT NULL,
                        ""Value"" decimal(24,6) NOT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MacroSeriesPoints_IndicatorKey_Date"" ON ""MacroSeriesPoints"" (""IndicatorKey"", ""Date"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MacroSeriesPoints_SystemId"" ON ""MacroSeriesPoints"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""MacroAlerts"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MacroAlerts"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""Zone"" TEXT NOT NULL,
                        ""IndicatorKey"" TEXT NOT NULL,
                        ""Rule"" TEXT NOT NULL,
                        ""ObservationDate"" TEXT NOT NULL,
                        ""Message"" TEXT NOT NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""SeenAt"" TEXT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MacroAlerts_Rule_IndicatorKey_ObservationDate"" ON ""MacroAlerts"" (""Rule"", ""IndicatorKey"", ""ObservationDate"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MacroAlerts_SystemId"" ON ""MacroAlerts"" (""SystemId"");
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas de noticias (SPEC-26-01): NewsStories, NewsArticles, NewsStoryEntities y NewsStoryCompanies, con
        /// SystemId desde su creación (el paso de identidad ya está hecho en las BD existentes) y sus índices, si no
        /// existen. Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureNewsTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""NewsStories"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_NewsStories"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""StoryDate"" TEXT NOT NULL,
                        ""FirstPublishedAt"" TEXT NOT NULL,
                        ""LastPublishedAt"" TEXT NOT NULL,
                        ""Title"" TEXT NOT NULL,
                        ""NormalizedTitle"" TEXT NOT NULL,
                        ""SourceWeight"" decimal(18,2) NOT NULL,
                        ""HasKeywords"" INTEGER NOT NULL,
                        ""AiScore"" INTEGER NULL,
                        ""AiSummary"" TEXT NULL,
                        ""AiScoredAt"" TEXT NULL,
                        ""AiStale"" INTEGER NOT NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );
                    CREATE INDEX IF NOT EXISTS ""IX_NewsStories_StoryDate"" ON ""NewsStories"" (""StoryDate"");
                    CREATE INDEX IF NOT EXISTS ""IX_NewsStories_FirstPublishedAt"" ON ""NewsStories"" (""FirstPublishedAt"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NewsStories_SystemId"" ON ""NewsStories"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""NewsArticles"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_NewsArticles"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""StoryId"" INTEGER NOT NULL,
                        ""SourceKey"" TEXT NULL,
                        ""Publisher"" TEXT NOT NULL,
                        ""Title"" TEXT NOT NULL,
                        ""Summary"" TEXT NULL,
                        ""Url"" TEXT NOT NULL,
                        ""PublishedAt"" TEXT NOT NULL,
                        ""DateEstimated"" INTEGER NOT NULL,
                        ""Channel"" TEXT NOT NULL,
                        ""FetchedAt"" TEXT NOT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NewsArticles_Url"" ON ""NewsArticles"" (""Url"");
                    CREATE INDEX IF NOT EXISTS ""IX_NewsArticles_StoryId"" ON ""NewsArticles"" (""StoryId"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NewsArticles_SystemId"" ON ""NewsArticles"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""NewsStoryEntities"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_NewsStoryEntities"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""StoryId"" INTEGER NOT NULL,
                        ""EntityKey"" TEXT NOT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NewsStoryEntities_StoryId_EntityKey"" ON ""NewsStoryEntities"" (""StoryId"", ""EntityKey"");
                    CREATE INDEX IF NOT EXISTS ""IX_NewsStoryEntities_EntityKey"" ON ""NewsStoryEntities"" (""EntityKey"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NewsStoryEntities_SystemId"" ON ""NewsStoryEntities"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""NewsStoryCompanies"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_NewsStoryCompanies"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""StoryId"" INTEGER NOT NULL,
                        ""CompanyId"" INTEGER NULL,
                        ""Symbol"" TEXT NULL
                    );
                    CREATE INDEX IF NOT EXISTS ""IX_NewsStoryCompanies_StoryId"" ON ""NewsStoryCompanies"" (""StoryId"");
                    CREATE INDEX IF NOT EXISTS ""IX_NewsStoryCompanies_CompanyId"" ON ""NewsStoryCompanies"" (""CompanyId"");
                    CREATE INDEX IF NOT EXISTS ""IX_NewsStoryCompanies_Symbol"" ON ""NewsStoryCompanies"" (""Symbol"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NewsStoryCompanies_SystemId"" ON ""NewsStoryCompanies"" (""SystemId"");
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas Budgets, BudgetLines y BudgetGeneratedMovements (presupuestos, SPEC-22-01) y sus índices
        /// si no existen. Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureBudgetTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""Budgets"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Budgets"" PRIMARY KEY AUTOINCREMENT,
                        ""Description"" TEXT NOT NULL,
                        ""Year"" INTEGER NOT NULL,
                        ""IsCurrent"" INTEGER NOT NULL DEFAULT 0,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );

                    CREATE INDEX IF NOT EXISTS ""IX_Budgets_Year"" ON ""Budgets"" (""Year"");

                    CREATE TABLE IF NOT EXISTS ""BudgetLines"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_BudgetLines"" PRIMARY KEY AUTOINCREMENT,
                        ""BudgetId"" INTEGER NOT NULL,
                        ""Kind"" TEXT NOT NULL,
                        ""Description"" TEXT NOT NULL,
                        ""Amount"" decimal(18,2) NOT NULL,
                        ""Periodicity"" TEXT NOT NULL,
                        ""GenerateMovements"" INTEGER NOT NULL DEFAULT 0,
                        ""GenerationTiming"" TEXT NULL,
                        ""Day"" INTEGER NULL,
                        ""Month"" INTEGER NULL,
                        ""DateFrom"" TEXT NULL,
                        ""DateTo"" TEXT NULL,
                        ""BankAccountName"" TEXT NULL,
                        ""Status"" TEXT NOT NULL,
                        ""CostType"" TEXT NOT NULL,
                        ""Category"" TEXT NOT NULL,
                        ""Notes"" TEXT NULL,
                        ""OriginLineId"" INTEGER NULL,
                        ""CreatedAt"" TEXT NOT NULL
                    );

                    CREATE INDEX IF NOT EXISTS ""IX_BudgetLines_BudgetId"" ON ""BudgetLines"" (""BudgetId"");

                    CREATE TABLE IF NOT EXISTS ""BudgetGeneratedMovements"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_BudgetGeneratedMovements"" PRIMARY KEY AUTOINCREMENT,
                        ""SeriesKey"" INTEGER NOT NULL,
                        ""PeriodStart"" TEXT NOT NULL,
                        ""DueDate"" TEXT NOT NULL,
                        ""BudgetLineId"" INTEGER NOT NULL,
                        ""BankOperationId"" INTEGER NULL,
                        ""GeneratedAt"" TEXT NOT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_BudgetGeneratedMovements_SeriesKey_PeriodStart""
                        ON ""BudgetGeneratedMovements"" (""SeriesKey"", ""PeriodStart"");
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas de patrones (SPEC-25-02): ChartPatterns, ChartPatternPoints, PatternSignals, TrackedSymbols y
        /// SymbolPricePoints, con SystemId desde su creación (el paso de identidad ya está hecho en las BD existentes) y sus
        /// índices, si no existen. Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureChartPatternTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""ChartPatterns"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ChartPatterns"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""Name"" TEXT NOT NULL,
                        ""Direction"" TEXT NOT NULL,
                        ""Granularity"" TEXT NOT NULL,
                        ""SourceCompanyId"" INTEGER NULL,
                        ""SourceSymbol"" TEXT NOT NULL,
                        ""SourceName"" TEXT NOT NULL,
                        ""CaptureFolder"" TEXT NULL,
                        ""FromDate"" TEXT NOT NULL,
                        ""ToDate"" TEXT NOT NULL,
                        ""Candles"" INTEGER NOT NULL,
                        ""Amount"" decimal(18,2) NOT NULL,
                        ""Commission"" decimal(18,2) NOT NULL,
                        ""TargetPct"" decimal(18,2) NOT NULL,
                        ""StopPct"" decimal(18,2) NOT NULL,
                        ""MaxCandles"" INTEGER NOT NULL,
                        ""VolumeFactor"" decimal(18,2) NOT NULL,
                        ""VolatilityFactor"" decimal(18,2) NOT NULL,
                        ""SegmentMarginPts"" decimal(18,2) NOT NULL,
                        ""Threshold"" decimal(18,2) NULL,
                        ""IsPaused"" INTEGER NOT NULL,
                        ""RelativeVolume"" decimal(18,6) NULL,
                        ""Volatility20"" decimal(18,6) NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL,
                        ""CalibratedAt"" TEXT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ChartPatterns_Name"" ON ""ChartPatterns"" (""Name"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ChartPatterns_SystemId"" ON ""ChartPatterns"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""ChartPatternPoints"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ChartPatternPoints"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""ChartPatternId"" INTEGER NOT NULL,
                        ""Position"" INTEGER NOT NULL,
                        ""Date"" TEXT NOT NULL,
                        ""Open"" decimal(18,4) NOT NULL,
                        ""High"" decimal(18,4) NOT NULL,
                        ""Low"" decimal(18,4) NOT NULL,
                        ""Close"" decimal(18,4) NOT NULL,
                        ""Volume"" INTEGER NOT NULL,
                        ""TradedValue"" decimal(18,2) NOT NULL,
                        ""Segment"" INTEGER NOT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ChartPatternPoints_ChartPatternId_Position"" ON ""ChartPatternPoints"" (""ChartPatternId"", ""Position"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ChartPatternPoints_SystemId"" ON ""ChartPatternPoints"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""PatternSignals"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PatternSignals"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""ChartPatternId"" INTEGER NOT NULL,
                        ""PatternName"" TEXT NOT NULL,
                        ""CompanyId"" INTEGER NULL,
                        ""TrackedSymbolId"" INTEGER NULL,
                        ""Symbol"" TEXT NOT NULL,
                        ""DisplayName"" TEXT NOT NULL,
                        ""Currency"" TEXT NOT NULL,
                        ""Granularity"" TEXT NOT NULL,
                        ""Direction"" TEXT NOT NULL,
                        ""SignalDate"" TEXT NOT NULL,
                        ""Score"" decimal(18,2) NOT NULL,
                        ""EntryPrice"" decimal(18,4) NOT NULL,
                        ""Amount"" decimal(18,2) NOT NULL,
                        ""Commission"" decimal(18,2) NOT NULL,
                        ""TargetPct"" decimal(18,2) NOT NULL,
                        ""StopPct"" decimal(18,2) NOT NULL,
                        ""MaxCandles"" INTEGER NOT NULL,
                        ""Status"" TEXT NOT NULL,
                        ""CloseReason"" TEXT NULL,
                        ""LastDate"" TEXT NOT NULL,
                        ""LastClose"" decimal(18,4) NOT NULL,
                        ""CandlesElapsed"" INTEGER NOT NULL,
                        ""ResultPct"" decimal(18,4) NOT NULL,
                        ""ResultAmount"" decimal(18,2) NOT NULL,
                        ""ClosedAt"" TEXT NULL,
                        ""CreatedAt"" TEXT NOT NULL
                    );
                    CREATE INDEX IF NOT EXISTS ""IX_PatternSignals_ChartPatternId"" ON ""PatternSignals"" (""ChartPatternId"");
                    CREATE INDEX IF NOT EXISTS ""IX_PatternSignals_Status"" ON ""PatternSignals"" (""Status"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PatternSignals_SystemId"" ON ""PatternSignals"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""TrackedSymbols"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_TrackedSymbols"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""Symbol"" TEXT NOT NULL,
                        ""Name"" TEXT NOT NULL,
                        ""Currency"" TEXT NOT NULL,
                        ""CreatedAt"" TEXT NOT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_TrackedSymbols_Symbol"" ON ""TrackedSymbols"" (""Symbol"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_TrackedSymbols_SystemId"" ON ""TrackedSymbols"" (""SystemId"");

                    CREATE TABLE IF NOT EXISTS ""SymbolPricePoints"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_SymbolPricePoints"" PRIMARY KEY AUTOINCREMENT,
                        ""SystemId"" TEXT NULL,
                        ""TrackedSymbolId"" INTEGER NOT NULL,
                        ""Date"" TEXT NOT NULL,
                        ""Open"" decimal(18,4) NOT NULL,
                        ""High"" decimal(18,4) NOT NULL,
                        ""Low"" decimal(18,4) NOT NULL,
                        ""Close"" decimal(18,4) NOT NULL,
                        ""Volume"" INTEGER NOT NULL,
                        ""FetchedAt"" TEXT NOT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SymbolPricePoints_TrackedSymbolId_Date"" ON ""SymbolPricePoints"" (""TrackedSymbolId"", ""Date"");
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SymbolPricePoints_SystemId"" ON ""SymbolPricePoints"" (""SystemId"");
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas BenchmarkIndices y BenchmarkPricePoints (índices para comparar en el gráfico, SPEC-05-04)
        /// y sus índices únicos si no existen. Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureBenchmarkTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""BenchmarkIndices"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_BenchmarkIndices"" PRIMARY KEY AUTOINCREMENT,
                        ""Name"" TEXT NOT NULL,
                        ""Symbol"" TEXT NOT NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_BenchmarkIndices_Symbol"" ON ""BenchmarkIndices"" (""Symbol"");

                    CREATE TABLE IF NOT EXISTS ""BenchmarkPricePoints"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_BenchmarkPricePoints"" PRIMARY KEY AUTOINCREMENT,
                        ""BenchmarkIndexId"" INTEGER NOT NULL,
                        ""Date"" TEXT NOT NULL,
                        ""Open"" decimal(18,4) NOT NULL,
                        ""High"" decimal(18,4) NOT NULL,
                        ""Low"" decimal(18,4) NOT NULL,
                        ""Close"" decimal(18,4) NOT NULL,
                        ""Volume"" INTEGER NOT NULL,
                        ""FetchedAt"" TEXT NOT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_BenchmarkPricePoints_BenchmarkIndexId_Date"" ON ""BenchmarkPricePoints"" (""BenchmarkIndexId"", ""Date"");
                ";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas de las capturas diarias de la cartera (SPEC-17-03): DailyPortfolioSnapshots (una fila por día)
        /// y DailyCompanySnapshots (una fila por empresa y día), con sus índices únicos si no existen. Son datos derivados
        /// que se pueden regenerar; sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureDailySnapshotTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""DailyPortfolioSnapshots"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DailyPortfolioSnapshots"" PRIMARY KEY AUTOINCREMENT,
                        ""Date"" TEXT NOT NULL,
                        ""CurrencyCode"" TEXT NOT NULL DEFAULT 'EUR',
                        ""CalculatedAt"" TEXT NOT NULL,
                        ""IsReconstructed"" INTEGER NOT NULL DEFAULT 0,
                        ""IsApproximate"" INTEGER NOT NULL DEFAULT 0,
                        ""ApproximateNote"" TEXT NULL,
                        ""TotalValue"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""TotalInvested"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""StocksValue"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""StocksInvested"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""FundsValue"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""FundsInvested"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""SafeHavenValue"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""SafeHavenInvested"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""RealEstateValue"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""RealEstateInvested"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""BankBalance"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""LiquidityPct"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""OpenInvested"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""OpenValue"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""OpenDividends"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""OpenReturnPct"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""OpenReturnWithDivPct"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DayBought"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DayBuyCount"" INTEGER NOT NULL DEFAULT 0,
                        ""AllInvested"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""AllValue"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""AllDividends"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""AllReturnPct"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""AllReturnWithDivPct"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""SoldCost"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""SoldProceeds"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""SoldResult"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""SoldReturnPct"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DaySoldNet"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DayNetContribution"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DayDividends"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DayCommissions"" decimal(18,2) NOT NULL DEFAULT 0
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_DailyPortfolioSnapshots_Date"" ON ""DailyPortfolioSnapshots"" (""Date"");
                    CREATE TABLE IF NOT EXISTS ""DailyCompanySnapshots"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DailyCompanySnapshots"" PRIMARY KEY AUTOINCREMENT,
                        ""Date"" TEXT NOT NULL,
                        ""CompanyId"" INTEGER NOT NULL,
                        ""CompanyName"" TEXT NOT NULL DEFAULT '',
                        ""Ticker"" TEXT NOT NULL DEFAULT '',
                        ""Sector"" TEXT NOT NULL DEFAULT '',
                        ""CurrencyCode"" TEXT NOT NULL DEFAULT 'EUR',
                        ""Shares"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""Price"" decimal(18,4) NOT NULL DEFAULT 0,
                        ""CostBase"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""ValueBase"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""DividendsBase"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""ReturnPct"" decimal(18,2) NOT NULL DEFAULT 0,
                        ""WeightPct"" decimal(18,2) NOT NULL DEFAULT 0
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_DailyCompanySnapshots_Date_CompanyId"" ON ""DailyCompanySnapshots"" (""Date"", ""CompanyId"");
                ";
                create.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea las tablas CurrencyPairs y CurrencyRatePoints (histórico diario de tipos de cambio, SPEC-01-09) y sus
        /// índices únicos si no existen. Sin claves foráneas. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureCurrencyHistoryTables(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""CurrencyPairs"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CurrencyPairs"" PRIMARY KEY AUTOINCREMENT,
                        ""CurrencyCode"" TEXT NOT NULL,
                        ""BaseCurrencyCode"" TEXT NOT NULL,
                        ""Symbol"" TEXT NOT NULL,
                        ""CreatedAt"" TEXT NOT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CurrencyPairs_CurrencyCode_BaseCurrencyCode"" ON ""CurrencyPairs"" (""CurrencyCode"", ""BaseCurrencyCode"");

                    CREATE TABLE IF NOT EXISTS ""CurrencyRatePoints"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CurrencyRatePoints"" PRIMARY KEY AUTOINCREMENT,
                        ""CurrencyPairId"" INTEGER NOT NULL,
                        ""Date"" TEXT NOT NULL,
                        ""Open"" decimal(18,6) NOT NULL,
                        ""High"" decimal(18,6) NOT NULL,
                        ""Low"" decimal(18,6) NOT NULL,
                        ""Close"" decimal(18,6) NOT NULL,
                        ""Volume"" INTEGER NOT NULL,
                        ""FetchedAt"" TEXT NOT NULL
                    );

                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CurrencyRatePoints_CurrencyPairId_Date"" ON ""CurrencyRatePoints"" (""CurrencyPairId"", ""Date"");
                ";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla WealthSnapshots (capturas mensuales del patrimonio, SPEC-17-01) y su índice
        /// único por año y mes si no existen. No toca ninguna otra tabla ni dato.
        /// </summary>
        public static void EnsureWealthSnapshotsTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using var create = connection.CreateCommand();
                create.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ""WealthSnapshots"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WealthSnapshots"" PRIMARY KEY AUTOINCREMENT,
                        ""Year"" INTEGER NOT NULL,
                        ""Month"" INTEGER NOT NULL,
                        ""CapturedAt"" TEXT NOT NULL,
                        ""CurrencyCode"" TEXT NOT NULL,
                        ""TotalPatrimony"" decimal(18,2) NOT NULL,
                        ""TotalInvested"" decimal(18,2) NOT NULL,
                        ""StocksValue"" decimal(18,2) NOT NULL,
                        ""StocksInvested"" decimal(18,2) NOT NULL,
                        ""FundsValue"" decimal(18,2) NOT NULL,
                        ""FundsInvested"" decimal(18,2) NOT NULL,
                        ""BankBalance"" decimal(18,2) NOT NULL,
                        ""SafeHavenValue"" decimal(18,2) NOT NULL,
                        ""SafeHavenInvested"" decimal(18,2) NOT NULL,
                        ""RealEstateValue"" decimal(18,2) NOT NULL,
                        ""RealEstateInvested"" decimal(18,2) NOT NULL,
                        ""ExcludedCompanies"" INTEGER NOT NULL DEFAULT 0,
                        ""Note"" TEXT NULL,
                        ""CreatedAt"" TEXT NOT NULL,
                        ""UpdatedAt"" TEXT NOT NULL
                    );
                ";
                create.ExecuteNonQuery();

                using var index = connection.CreateCommand();
                index.CommandText = @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WealthSnapshots_Year_Month"" ON ""WealthSnapshots"" (""Year"", ""Month"");";
                index.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Añade las columnas nulas ExchangeRate y ExchangeRateTo a Operations si faltan (SPEC-01-03).
        /// Las operaciones existentes se quedan sin tipo de cambio.
        /// </summary>
        public static void EnsureOperationExchangeRateColumns(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "Operations");
                AddColumnIfMissing(connection, existingColumns, "Operations", "ExchangeRate", "decimal(18,6) NULL");
                AddColumnIfMissing(connection, existingColumns, "Operations", "ExchangeRateTo", "TEXT NULL");
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Crea la tabla MarketCompanies si no existe y la carga desde MarketCatalogData cuando la versión
        /// guardada en AppSettings (clave MarketCatalogVersion) es distinta de la de la aplicación.
        /// El catálogo es de solo lectura, así que se rehace entero en una transacción; no toca
        /// CompanyDetails ni Operations. Debe ejecutarse después de EnsureAppSettingsTable.
        /// </summary>
        public static void EnsureMarketCatalogTable(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                using (var create = connection.CreateCommand())
                {
                    create.CommandText = @"
                        CREATE TABLE IF NOT EXISTS ""MarketCompanies"" (
                            ""Ticker"" TEXT NOT NULL COLLATE NOCASE CONSTRAINT ""PK_MarketCompanies"" PRIMARY KEY,
                            ""Name"" TEXT NOT NULL,
                            ""CountryCode"" TEXT NOT NULL,
                            ""Indices"" TEXT NOT NULL
                        );
                    ";
                    create.ExecuteNonQuery();
                }

                string? savedVersion;
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = @"SELECT ""TextValue"" FROM ""AppSettings"" WHERE ""Key"" = 'MarketCatalogVersion';";
                    savedVersion = check.ExecuteScalar() as string;
                }

                if (savedVersion == MarketCatalogData.Version)
                {
                    return;
                }

                // En una BD antigua aún no existe SystemId: lo rellena después EnsureRecordIdentity (SPEC-19-01)
                var catalogHasSystemId = GetExistingColumns(connection, "MarketCompanies").Contains("SystemId");
                var settingsHaveSystemId = GetExistingColumns(connection, "AppSettings").Contains("SystemId");

                using var transaction = connection.BeginTransaction();

                using (var clear = connection.CreateCommand())
                {
                    clear.Transaction = transaction;
                    clear.CommandText = @"DELETE FROM ""MarketCompanies"";";
                    clear.ExecuteNonQuery();
                }

                using (var insert = connection.CreateCommand())
                {
                    insert.Transaction = transaction;
                    insert.CommandText = (catalogHasSystemId
                                           ? @"INSERT INTO ""MarketCompanies"" (""Ticker"", ""Name"", ""CountryCode"", ""Indices"", ""SystemId"")
                                           VALUES ($ticker, $name, $country, $indices, $systemId)"
                                           : @"INSERT INTO ""MarketCompanies"" (""Ticker"", ""Name"", ""CountryCode"", ""Indices"")
                                           VALUES ($ticker, $name, $country, $indices)") + @"
                                           ON CONFLICT(""Ticker"") DO UPDATE SET ""Name"" = excluded.""Name"",
                                               ""CountryCode"" = excluded.""CountryCode"", ""Indices"" = excluded.""Indices"";";
                    var ticker = AddParameter(insert, "$ticker", string.Empty);
                    var name = AddParameter(insert, "$name", string.Empty);
                    var country = AddParameter(insert, "$country", string.Empty);
                    var indices = AddParameter(insert, "$indices", string.Empty);
                    var systemId = catalogHasSystemId ? AddParameter(insert, "$systemId", string.Empty) : null;

                    foreach (var entry in MarketCatalogData.Entries)
                    {
                        ticker.Value = entry.Ticker;
                        name.Value = entry.Name;
                        country.Value = entry.CountryCode;
                        indices.Value = entry.Indices;
                        if (systemId != null)
                        {
                            systemId.Value = NewSystemId();
                        }

                        insert.ExecuteNonQuery();
                    }
                }

                using (var mark = connection.CreateCommand())
                {
                    mark.Transaction = transaction;
                    mark.CommandText = (settingsHaveSystemId
                                         ? @"INSERT INTO ""AppSettings"" (""Key"", ""TextValue"", ""UpdatedAt"", ""SystemId"") VALUES ('MarketCatalogVersion', $version, $now, $systemId)"
                                         : @"INSERT INTO ""AppSettings"" (""Key"", ""TextValue"", ""UpdatedAt"") VALUES ('MarketCatalogVersion', $version, $now)") + @"
                                         ON CONFLICT(""Key"") DO UPDATE SET ""TextValue"" = excluded.""TextValue"", ""UpdatedAt"" = excluded.""UpdatedAt"";";
                    AddParameter(mark, "$version", MarketCatalogData.Version);
                    if (settingsHaveSystemId)
                    {
                        AddParameter(mark, "$systemId", NewSystemId());
                    }

                    AddParameter(mark, "$now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fffffff"));
                    mark.ExecuteNonQuery();
                }

                transaction.Commit();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Repara el total invertido de los inmuebles creados antes de la corrección de alta: quedaban con
        /// TotalInvested = 0 y el patrimonio no los sumaba. Solo toca los que tienen un total imposible
        /// (menor que el precio de compra) y lo deja en precio de compra + gastos. Es idempotente.
        /// </summary>
        public static void RepairPropertyTotals(AppDbContext context)
        {
            var broken = context.Properties
                .AsEnumerable()
                .Where(p => p.TotalInvested < p.PurchasePrice)
                .ToList();

            if (broken.Count == 0)
            {
                return;
            }

            var expensesByProperty = context.PropertyOperations
                .Where(o => o.Category == "Gasto")
                .AsEnumerable()
                .GroupBy(o => o.PropertyName)
                .ToDictionary(g => g.Key, g => g.Sum(o => Math.Abs(o.Amount)));

            foreach (var property in broken)
            {
                property.TotalInvested = property.PurchasePrice +
                    (expensesByProperty.TryGetValue(property.Name, out var expenses) ? expenses : 0m);
                property.UpdatedAt = DateTime.Now;
            }

            context.SaveChanges();
            context.ChangeTracker.Clear();
        }

        private static System.Data.Common.DbParameter AddParameter(System.Data.Common.DbCommand command, string name, string value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
            return parameter;
        }

        /// <summary>
        /// Verifica que la tabla BankAccounts tenga la columna OpeningBalance (saldo inicial).
        /// Solo al crearla calcula su valor como saldo actual menos el efecto de los movimientos
        /// de cada cuenta, de modo que el saldo mostrado no cambia. Si ya existe, no hace nada.
        /// </summary>
        public static void EnsureBankAccountOpeningBalanceColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "BankAccounts");
                if (existingColumns.Contains("OpeningBalance"))
                {
                    return;
                }

                AddColumnIfMissing(connection, existingColumns, "BankAccounts", "OpeningBalance", "decimal(18,2) NOT NULL DEFAULT 0");

                using var command = connection.CreateCommand();
                command.CommandText = @"
                    UPDATE ""BankAccounts"" SET ""OpeningBalance"" = ""CurrentBalance"" - COALESCE((
                        SELECT SUM(CASE
                            WHEN ""Type"" IN ('Ingreso', 'Intereses', 'Traspaso Entrada') THEN ABS(""Amount"")
                            WHEN ""Type"" IN ('Gasto', 'Comisiones', 'Traspaso Salida') THEN -ABS(""Amount"")
                            ELSE 0 END)
                        FROM ""BankOperations""
                        WHERE ""BankOperations"".""AccountName"" = ""BankAccounts"".""Name""), 0);";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Verifica que la tabla BankOperations tenga la columna SaleHistoryId (ingreso generado por una venta,
        /// SPEC-02-04) y su índice. Columna nula: no toca los datos existentes.
        /// </summary>
        public static void EnsureBankOperationSaleColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "BankOperations");

                AddColumnIfMissing(connection, existingColumns, "BankOperations", "SaleHistoryId", "INTEGER NULL");

                using var command = connection.CreateCommand();
                command.CommandText = @"CREATE INDEX IF NOT EXISTS ""IX_BankOperations_SaleHistoryId"" ON ""BankOperations"" (""SaleHistoryId"");";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Verifica que la tabla BankOperations tenga la columna OperationId (movimiento generado por una compra
        /// o un dividendo, SPEC-02-06) y su índice. Columna nula: no toca los datos existentes.
        /// </summary>
        public static void EnsureBankOperationTradeColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "BankOperations");

                AddColumnIfMissing(connection, existingColumns, "BankOperations", "OperationId", "INTEGER NULL");

                using var command = connection.CreateCommand();
                command.CommandText = @"CREATE INDEX IF NOT EXISTS ""IX_BankOperations_OperationId"" ON ""BankOperations"" (""OperationId"");";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Verifica que la tabla BankOperations tenga la columna TransferId (patas de un traspaso entre cuentas,
        /// SPEC-10-02) y su índice. Columna nula: no toca los datos existentes.
        /// </summary>
        public static void EnsureBankOperationTransferColumn(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var existingColumns = GetExistingColumns(connection, "BankOperations");

                AddColumnIfMissing(connection, existingColumns, "BankOperations", "TransferId", "INTEGER NULL");

                using var command = connection.CreateCommand();
                command.CommandText = @"CREATE INDEX IF NOT EXISTS ""IX_BankOperations_TransferId"" ON ""BankOperations"" (""TransferId"");";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>
        /// Añade la columna ImportedAt a las tablas que se pueden importar desde Excel (SPEC-20-04). No toca los datos.
        /// </summary>
        public static void EnsureImportedAtColumns(AppDbContext context)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                foreach (var table in ImportTrackedTables)
                {
                    var existingColumns = GetExistingColumns(connection, table);
                    AddColumnIfMissing(connection, existingColumns, table, "ImportedAt", "TEXT NULL");
                }
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        private const string SystemIdsMark = "RecordIdentity.SystemIds";

        private static readonly string[] SystemIdTables =
        {
            "AppSettings", "BankAccounts", "BankOperations", "BenchmarkIndices", "BenchmarkPricePoints", "BudgetGeneratedMovements", "BudgetLines", "Budgets",
            "ChartDrawings", "ChartMarks", "CompanyDetails", "Countries", "CurrencyPairs", "CurrencyRatePoints", "DailyCompanySnapshots", "DailyPortfolioSnapshots", "DividendPayments",
            "ExchangeRates", "FinancialRecords", "FundOperations", "FundValueHistories", "Funds", "MarketCompanies", "Operations", "PriceHistoryPoints",
            "Properties", "PropertyDocuments", "PropertyOperations", "SafeHavenAssets", "SafeHavenOperations", "SalesHistory", "WatchlistItems", "Watchlists", "WealthSnapshots",
            "MacroAlerts", "MacroSeriesPoints", "NewsArticles", "NewsStories", "NewsStoryCompanies", "NewsStoryEntities",
            "ChartPatterns", "ChartPatternPoints", "PatternSignals", "TrackedSymbols", "SymbolPricePoints"
        };

        // Enlaces hijo → padre de cada módulo migrado (SPEC-19-01); el nombre se conserva como texto
        private static readonly (string Mark, (string Child, string IdColumn, string NameColumn, string Parent)[] Links)[] RecordLinkSteps =
        {
            ("RecordIdentity.Links.SafeHaven", new[] { ("SafeHavenOperations", "AssetId", "AssetName", "SafeHavenAssets") }),
            ("RecordIdentity.Links.Properties", new[] { ("PropertyOperations", "PropertyId", "PropertyName", "Properties") }),
            ("RecordIdentity.Links.Funds", new[]
            {
                ("FundOperations", "FundId", "FundName", "Funds"),
                ("FundValueHistories", "FundId", "FundName", "Funds")
            }),
            (BankLinksMark, new[]
            {
                ("BankOperations", "BankAccountId", "AccountName", "BankAccounts"),
                ("BudgetLines", "BankAccountId", "BankAccountName", "BankAccounts")
            }),
            ("RecordIdentity.Links.Companies", new[]
            {
                ("Operations", "CompanyId", "CompanyName", "CompanyDetails"),
                ("SalesHistory", "CompanyId", "CompanyName", "CompanyDetails")
            })
        };

        private const string BankLinksMark = "RecordIdentity.Links.Bank";

        // GUID en mayúsculas, el formato con el que EF guarda los Guid en SQLite
        private const string NewGuidSql = @"upper(hex(randomblob(4))) || '-' || upper(hex(randomblob(2))) || '-4' || substr(upper(hex(randomblob(2))), 2) || '-'
            || substr('89AB', abs(random()) % 4 + 1, 1) || substr(upper(hex(randomblob(2))), 2) || '-' || upper(hex(randomblob(6)))";

        private static string NewSystemId() => Guid.NewGuid().ToString().ToUpperInvariant();

        /// <summary>
        /// Identidad de los registros (SPEC-19-01): SystemId en todas las tablas y enlaces hijo → padre por Id. Cada paso corre
        /// una sola vez (marca en AppSettings). Con pasos pendientes guarda antes una copia de la BD; si la copia falla, lanza
        /// la excepción sin haber tocado nada: la app no puede arrancar sin estas columnas. Debe ir tras crear todas las tablas.
        /// </summary>
        public static void EnsureRecordIdentity(AppDbContext context, string backupFolder)
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
            {
                connection.Open();
            }

            try
            {
                var systemIdsPending = !HasIdentityMark(connection, SystemIdsMark);
                var linkSteps = RecordLinkSteps.Where(step => !HasIdentityMark(connection, step.Mark)).ToList();
                if (!systemIdsPending && linkSteps.Count == 0)
                {
                    return;
                }

                BackupBeforeMigration(connection, backupFolder);

                if (systemIdsPending)
                {
                    EnsureSystemIds(connection);
                }

                foreach (var step in linkSteps)
                {
                    EnsureRecordLinks(connection, step.Mark, step.Links);
                }
            }
            finally
            {
                if (shouldClose)
                {
                    connection.Close();
                }
            }
        }

        // La marca solo existe tras crear la columna SystemId de AppSettings: una BD antigua no tiene ninguna
        private static bool HasIdentityMark(System.Data.Common.DbConnection connection, string mark)
        {
            using var command = connection.CreateCommand();
            command.CommandText = @"SELECT COUNT(1) FROM ""AppSettings"" WHERE ""Key"" = $key;";
            AddParameter(command, "$key", mark);
            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }

        private static void WriteIdentityMark(System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction transaction, string mark)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"INSERT OR IGNORE INTO ""AppSettings"" (""Key"", ""TextValue"", ""UpdatedAt"", ""SystemId"") VALUES ($key, '1', $now, $systemId);";
            AddParameter(command, "$key", mark);
            AddParameter(command, "$now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fffffff"));
            AddParameter(command, "$systemId", NewSystemId());
            command.ExecuteNonQuery();
        }

        // VACUUM INTO da una copia coherente con la BD abierta y solo crea un fichero nuevo
        private static void BackupBeforeMigration(System.Data.Common.DbConnection connection, string backupFolder)
        {
            try
            {
                Directory.CreateDirectory(backupFolder);
                var path = Path.Combine(backupFolder, $"pre-migration_{DateTime.Now:yyyyMMdd_HHmmss_fff}.db");

                using var command = connection.CreateCommand();
                command.CommandText = "VACUUM INTO '" + path.Replace("'", "''") + "'";
                command.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"No se pudo copiar la base de datos antes de migrar: {ex.Message}");
                throw new InvalidOperationException("No se pudo hacer la copia de seguridad previa a la migración. La base de datos no se ha modificado.", ex);
            }
        }

        private static void EnsureSystemIds(System.Data.Common.DbConnection connection)
        {
            // Añadir una columna vacía no cambia ningún dato; el relleno y la marca van juntos en la transacción
            foreach (var table in SystemIdTables)
            {
                AddColumnIfMissing(connection, GetExistingColumns(connection, table), table, "SystemId", "TEXT NULL");
            }

            using var transaction = connection.BeginTransaction();
            foreach (var table in SystemIdTables)
            {
                using var fill = connection.CreateCommand();
                fill.Transaction = transaction;
                fill.CommandText = $@"UPDATE ""{table}"" SET ""SystemId"" = {NewGuidSql} WHERE ""SystemId"" IS NULL;
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_{table}_SystemId"" ON ""{table}"" (""SystemId"");";
                fill.ExecuteNonQuery();
            }

            WriteIdentityMark(connection, transaction, SystemIdsMark);
            transaction.Commit();
        }

        private static void EnsureRecordLinks(
            System.Data.Common.DbConnection connection,
            string mark,
            (string Child, string IdColumn, string NameColumn, string Parent)[] links)
        {
            foreach (var link in links)
            {
                AddColumnIfMissing(connection, GetExistingColumns(connection, link.Child), link.Child, link.IdColumn, "INTEGER NULL");
            }

            using var transaction = connection.BeginTransaction();
            foreach (var link in links)
            {
                // Primero el nombre exacto y, en lo que quede, sin espacios sobrantes (hay nombres guardados con espacios al final)
                using var fill = connection.CreateCommand();
                fill.Transaction = transaction;
                fill.CommandText = $@"
                    CREATE INDEX IF NOT EXISTS ""IX_{link.Child}_{link.IdColumn}"" ON ""{link.Child}"" (""{link.IdColumn}"");
                    UPDATE ""{link.Child}"" SET ""{link.IdColumn}"" = (SELECT p.""Id"" FROM ""{link.Parent}"" p WHERE p.""Name"" = ""{link.Child}"".""{link.NameColumn}"" ORDER BY p.""Id"" LIMIT 1)
                        WHERE ""{link.IdColumn}"" IS NULL;
                    UPDATE ""{link.Child}"" SET ""{link.IdColumn}"" = (SELECT p.""Id"" FROM ""{link.Parent}"" p WHERE TRIM(p.""Name"") = TRIM(""{link.Child}"".""{link.NameColumn}"") ORDER BY p.""Id"" LIMIT 1)
                        WHERE ""{link.IdColumn}"" IS NULL;";
                fill.ExecuteNonQuery();
            }

            if (mark == BankLinksMark)
            {
                ConvertBudgetDefaultAccount(connection, transaction);
            }

            WriteIdentityMark(connection, transaction, mark);
            transaction.Commit();
        }

        // La cuenta por defecto de los presupuestos pasa de nombre a Id: renombrar la cuenta ya no la pierde
        private static void ConvertBudgetDefaultAccount(System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction transaction)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"INSERT OR IGNORE INTO ""AppSettings"" (""Key"", ""TextValue"", ""UpdatedAt"", ""SystemId"")
                SELECT 'Budgets.DefaultAccountId', CAST(b.""Id"" AS TEXT), $now, $systemId
                FROM ""AppSettings"" s JOIN ""BankAccounts"" b ON TRIM(b.""Name"") = TRIM(s.""TextValue"")
                WHERE s.""Key"" = 'Budgets.DefaultAccountName'
                ORDER BY (b.""Name"" = s.""TextValue"") DESC, b.""Id""
                LIMIT 1;";
            AddParameter(command, "$now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fffffff"));
            AddParameter(command, "$systemId", NewSystemId());
            command.ExecuteNonQuery();
        }

        private static readonly string[] ImportTrackedTables =
        {
            "CompanyDetails", "Operations", "DividendPayments", "ChartMarks", "BenchmarkIndices", "Countries", "Funds", "FundOperations", "FundValueHistories", "BankAccounts", "BankOperations", "SafeHavenAssets", "SafeHavenOperations", "Properties", "PropertyOperations", "Budgets", "BudgetLines"
        };

        private static HashSet<string> GetExistingColumns(System.Data.Common.DbConnection connection, string tableName)
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info(\"{tableName}\");";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                // La columna "name" está en el índice 1 del resultado de PRAGMA table_info
                columns.Add(reader.GetString(1));
            }

            return columns;
        }

        private static void AddColumnIfMissing(
            System.Data.Common.DbConnection connection,
            HashSet<string> existingColumns,
            string tableName,
            string columnName,
            string columnDefinition)
        {
            if (existingColumns.Contains(columnName))
            {
                return;
            }

            using var command = connection.CreateCommand();
            command.CommandText = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {columnDefinition};";
            command.ExecuteNonQuery();

            existingColumns.Add(columnName);
        }
    }
}
