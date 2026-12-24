using System.Globalization;
using FINANCEAPP.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Exporta e importa la copia cifrada de la base (SPEC-27-01, plan §3). Exportar nunca modifica la base (la copia
    /// sale con <c>VACUUM INTO</c>); importar (Android y, desde el 13/12/2026, Windows: RF-16) sustituye la base de una
    /// vez, al final, tras comprobarlo todo y guardar una copia de la actual.
    /// </summary>
    public class DatabaseTransferService : IDatabaseTransferService
    {
        private const string ImportedCopyKey = "Mobile.ImportedCopyDate";
        private const string BackupPrefix = "antes-de-importar-";
        private const int BackupsToKeep = 3;
        private static readonly string[] RequiredTables = { "CompanyDetails", "Operations", "AppSettings" };

        private readonly AppDbContext _context;
        private readonly IAppSettingsService _appSettings;
        private readonly DbAccessGate _gate;

        public DatabaseTransferService(AppDbContext context, IAppSettingsService appSettings, DbAccessGate gate)
        {
            _context = context;
            _appSettings = appSettings;
            _gate = gate;
        }

        // Cambio 13/12/2026 (RF-16): también en el PC, en Producción y Desarrollo
        public bool CanImport => AppPlatform.IsAndroid || OperatingSystem.IsWindows();

        public DateTime? ImportedCopyDate
        {
            get
            {
                if (!AppPlatform.IsAndroid)
                {
                    return null;
                }

                var text = ReadImportMarker() ?? Preferences.Default.Get(ImportedCopyKey, string.Empty);
                return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date) ? date : null;
            }
        }

        public async Task<DatabaseExportResult> ExportAsync(string password, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(password) || password.Length < DatabaseCopyFormat.MinPasswordLength)
            {
                return new DatabaseExportResult { ErrorMessage = $"La contraseña debe tener al menos {DatabaseCopyFormat.MinPasswordLength} caracteres." };
            }

            var createdAt = DateTime.Now;
            var fileName = $"financeapp-copia-{createdAt:yyyyMMdd-HHmm}{DatabaseCopyFormat.Extension}";
            string targetFolder;
            if (AppPlatform.IsAndroid)
            {
                targetFolder = AppEnvironment.CacheFolder;
            }
            else
            {
                targetFolder = _appSettings.GetExcelSettings().EffectiveFolder;
                if (!Directory.Exists(targetFolder))
                {
                    return new DatabaseExportResult { ErrorMessage = $"No se encuentra la carpeta {targetFolder}. Cámbiala en el apartado «Excel» de Configuración." };
                }
            }

            Directory.CreateDirectory(AppEnvironment.CacheFolder);
            var tempPath = Path.Combine(AppEnvironment.CacheFolder, $"export-{Guid.NewGuid():N}.db");
            try
            {
                // Copia coherente con la base abierta, como las copias previas a importar un Excel
                await _gate.RunAsync(() => _context.Database.ExecuteSqlRawAsync("VACUUM INTO '" + tempPath.Replace("'", "''") + "'", cancellationToken), cancellationToken);

                var header = new DatabaseCopyHeader
                {
                    CreatedAt = createdAt,
                    AppVersion = AppInfo.Current.VersionString,
                    Tables = ReadSchema(tempPath),
                    Origin = AppPlatform.IsAndroid ? DatabaseCopyOrigin.Mobile : DatabaseCopyOrigin.Pc,
                    BasedOnCopyAt = AppPlatform.IsAndroid ? ImportedCopyDate : null
                };

                var database = await File.ReadAllBytesAsync(tempPath, cancellationToken);
                var content = await Task.Run(() => DatabaseCopyFormat.Write(database, password, header), cancellationToken);

                var targetPath = UniquePath(targetFolder, fileName);
                await File.WriteAllBytesAsync(targetPath, content, cancellationToken);

                if (AppPlatform.IsAndroid)
                {
                    await Share.Default.RequestAsync(new ShareFileRequest { Title = "Copia de FINANCEAPP", File = new ShareFile(targetPath) });
                    return new DatabaseExportResult { Success = true, Shared = true, FilePath = targetPath };
                }

                return new DatabaseExportResult { Success = true, FilePath = targetPath };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new DatabaseExportResult { ErrorMessage = $"No se ha podido crear la copia: {ex.Message}" };
            }
            finally
            {
                TryDelete(tempPath);
            }
        }

        public async Task<DatabaseImportCheck> InspectAsync(Stream file, string password, CancellationToken cancellationToken = default)
        {
            if (!CanImport)
            {
                return new DatabaseImportCheck { ErrorMessage = "Importar la base no está disponible en este equipo." };
            }

            byte[] content;
            using (var buffer = new MemoryStream())
            {
                await file.CopyToAsync(buffer, cancellationToken);
                content = buffer.ToArray();
            }

            var header = DatabaseCopyFormat.ReadHeader(content, out var headerError);
            if (header == null)
            {
                return new DatabaseImportCheck { ErrorMessage = headerError };
            }

            var database = await Task.Run(() => DatabaseCopyFormat.Read(content, password ?? string.Empty), cancellationToken);
            if (database == null)
            {
                return new DatabaseImportCheck { ErrorMessage = "No se ha podido abrir la copia: la contraseña no es correcta o el fichero está dañado." };
            }

            var databaseFolder = Path.GetDirectoryName(AppEnvironment.DatabasePath)!;
            if (!HasFreeSpace(databaseFolder, database.LongLength * 2))
            {
                return new DatabaseImportCheck { ErrorMessage = $"No hay espacio libre suficiente en {DeviceName} para importar la copia." };
            }

            var decryptedPath = Path.Combine(databaseFolder, "financeapp.import.tmp");
            TryDelete(decryptedPath);
            await File.WriteAllBytesAsync(decryptedPath, database, cancellationToken);

            try
            {
                var problem = CheckDatabase(decryptedPath);
                if (problem != null)
                {
                    TryDelete(decryptedPath);
                    return new DatabaseImportCheck { ErrorMessage = problem };
                }

                var currentSchema = await _gate.RunAsync(() => Task.FromResult(ReadSchema(_context.Database.GetDbConnection())), cancellationToken);
                return new DatabaseImportCheck
                {
                    CreatedAt = header.CreatedAt,
                    DecryptedPath = decryptedPath,
                    VersionWarning = HasUnknownSchema(header.Tables, currentSchema)
                        ? $"La copia viene de una versión de la app más nueva que la de {DeviceName}. Actualiza la app para ver todo."
                        : null,
                    Origin = header.Origin,
                    BasedOnCopyAt = header.BasedOnCopyAt
                };
            }
            catch (Exception ex)
            {
                TryDelete(decryptedPath);
                return new DatabaseImportCheck { ErrorMessage = $"No se ha podido comprobar la copia: {ex.Message}" };
            }
        }

        public async Task<DatabaseImportResult> ImportAsync(DatabaseImportCheck check)
        {
            if (!CanImport)
            {
                return new DatabaseImportResult { ErrorMessage = "Importar la base no está disponible en este equipo." };
            }

            if (!check.IsValid || !File.Exists(check.DecryptedPath))
            {
                return new DatabaseImportResult { ErrorMessage = "La copia ya no está preparada. Vuelve a elegir el fichero." };
            }

            // Las descargas de Inicio y de las listas pasan por la puerta: se retiene hasta que la app se cierre
            IDisposable lease;
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                try
                {
                    lease = await _gate.HoldAsync(timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    return new DatabaseImportResult { ErrorMessage = "Hay una descarga en curso. Espera unos segundos y vuelve a intentarlo." };
                }
            }

            var databasePath = AppEnvironment.DatabasePath;
            try
            {
                // Copia de la base actual: en el móvil se conservan las 3 últimas; en el PC no se borra ninguna (RF-16)
                var backupFolder = AppEnvironment.ImportBackupsFolder;
                Directory.CreateDirectory(backupFolder);
                var backupPath = Path.Combine(backupFolder, $"{BackupPrefix}{DateTime.Now:yyyyMMdd-HHmmss}.db");
                await _context.Database.ExecuteSqlRawAsync("VACUUM INTO '" + backupPath.Replace("'", "''") + "'");
                if (AppPlatform.IsAndroid)
                {
                    PruneBackups(backupFolder);
                }

                // Cerrar todas las conexiones antes de tocar el fichero
                _context.ChangeTracker.Clear();
                await _context.Database.CloseConnectionAsync();
                SqliteConnection.ClearAllPools();

                // Un -wal o -shm de la base anterior estropearía la nueva
                TryDelete(databasePath + "-wal");
                TryDelete(databasePath + "-shm");
                File.Move(check.DecryptedPath!, databasePath, overwrite: true);

                // La franja «Copia del PC del …» solo existe en el móvil
                if (AppPlatform.IsAndroid)
                {
                    WriteImportMarker(check.CreatedAt);
                }

                return new DatabaseImportResult { Success = true, BackupPath = backupPath };
            }
            catch (Exception ex)
            {
                lease.Dispose();
                TryDelete(check.DecryptedPath!);
                return new DatabaseImportResult { ErrorMessage = $"No se ha podido importar la copia; la base de {DeviceName} no ha cambiado: {ex.Message}" };
            }
        }

        public void Discard(DatabaseImportCheck check)
        {
            if (check.DecryptedPath != null)
            {
                TryDelete(check.DecryptedPath);
            }
        }

        // ---------------------------------------------------------------- Ayudas

        private static string DeviceName => AppPlatform.IsAndroid ? "este móvil" : "este PC";

        // La fecha de la copia se guarda en un fichero junto a la base: la app se cierra justo después de importar y
        // Preferences escribe en segundo plano en Android, así que allí se perdía (SPEC-27-01, corrección 12/12/2026)
        private static string ImportMarkerPath =>
            Path.Combine(Path.GetDirectoryName(AppEnvironment.DatabasePath)!, "mobile-import.txt");

        private static string? ReadImportMarker()
        {
            try
            {
                return File.Exists(ImportMarkerPath) ? File.ReadAllText(ImportMarkerPath).Trim() : null;
            }
            catch
            {
                return null;
            }
        }

        private static void WriteImportMarker(DateTime createdAt)
        {
            try
            {
                File.WriteAllText(ImportMarkerPath, createdAt.ToString("o", CultureInfo.InvariantCulture));
            }
            catch
            {
                // La base ya está importada: que falle el aviso no convierte la importación en un error
            }
        }

        private static Dictionary<string, List<string>> ReadSchema(string databasePath)
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString());
            return ReadSchema(connection);
        }

        private static Dictionary<string, List<string>> ReadSchema(System.Data.Common.DbConnection connection)
        {
            var wasOpen = connection.State == System.Data.ConnectionState.Open;
            if (!wasOpen)
            {
                connection.Open();
            }

            try
            {
                var tables = new List<string>();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'";
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        tables.Add(reader.GetString(0));
                    }
                }

                var schema = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var table in tables)
                {
                    var columns = new List<string>();
                    using var command = connection.CreateCommand();
                    command.CommandText = "SELECT name FROM pragma_table_info($table)";
                    var parameter = command.CreateParameter();
                    parameter.ParameterName = "$table";
                    parameter.Value = table;
                    command.Parameters.Add(parameter);
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        columns.Add(reader.GetString(0));
                    }

                    schema[table] = columns;
                }

                return schema;
            }
            finally
            {
                if (!wasOpen)
                {
                    connection.Close();
                }
            }
        }

        // Tablas o columnas de la copia que la base de este móvil no tiene: la copia es de una app más nueva
        private static bool HasUnknownSchema(Dictionary<string, List<string>> copy, Dictionary<string, List<string>> current)
        {
            foreach (var (table, columns) in copy)
            {
                if (!current.TryGetValue(table, out var known))
                {
                    return true;
                }

                if (columns.Any(c => !known.Contains(c, StringComparer.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        // Devuelve el motivo si el fichero descifrado no es una base de la app, o null si está bien
        private static string? CheckDatabase(string path)
        {
            try
            {
                using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
                {
                    DataSource = path,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString());
                connection.Open();

                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "PRAGMA quick_check";
                    if (!string.Equals(command.ExecuteScalar() as string, "ok", StringComparison.OrdinalIgnoreCase))
                    {
                        return "La base de la copia está dañada.";
                    }
                }

                var schema = ReadSchema(connection);
                return RequiredTables.All(schema.ContainsKey) ? null : "La copia no contiene una base de FINANCEAPP.";
            }
            catch (SqliteException)
            {
                return "La copia no contiene una base de FINANCEAPP.";
            }
        }

        private static void PruneBackups(string folder)
        {
            foreach (var old in Directory.GetFiles(folder, BackupPrefix + "*.db")
                         .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
                         .Skip(BackupsToKeep))
            {
                TryDelete(old);
            }
        }

        private static bool HasFreeSpace(string folder, long bytes)
        {
            try
            {
                return new DriveInfo(folder).AvailableFreeSpace > bytes;
            }
            catch
            {
                // Si la plataforma no lo dice, se intenta igual: escribir falla antes de tocar la base
                return true;
            }
        }

        // Nunca se sobrescribe un fichero: sufijo -2, -3…
        private static string UniquePath(string folder, string fileName)
        {
            var path = Path.Combine(folder, fileName);
            var name = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);
            for (var i = 2; File.Exists(path); i++)
            {
                path = Path.Combine(folder, $"{name}-{i}{extension}");
            }

            return path;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Un temporal que no se puede borrar no impide seguir
            }
        }
    }
}
