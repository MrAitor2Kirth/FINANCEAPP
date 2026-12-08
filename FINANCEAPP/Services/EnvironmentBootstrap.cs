using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Fallo de la preparación de Producción. Quien lo captura enseña el motivo y cierra la app sin haber abierto
    /// ninguna base de datos (SPEC-19-02, RF-3 y RF-4).
    /// </summary>
    public sealed class EnvironmentBootstrapException : Exception
    {
        public EnvironmentBootstrapException(string message) : base(message) { }
    }

    /// <summary>
    /// Preparación de la carpeta de Producción antes de abrir la base de datos (SPEC-19-02): copia inicial de la base
    /// de Desarrollo, copia previa a actualizar, copia diaria y poda. No usa tipos de MAUI: recibe las rutas por
    /// parámetro para poder probarla fuera de la app con bases de datos de mentira.
    /// </summary>
    public static class EnvironmentBootstrap
    {
        public const int DailyBackupsToKeep = 7;
        public const int PreUpdateBackupsToKeep = 5;

        private static readonly Regex DailyName = new(@"^financeapp-\d{4}-\d{2}-\d{2}\.db$", RegexOptions.Compiled);
        private static readonly Regex PreUpdateName = new(@"^antes-de-actualizar-\d{4}-\d{2}-\d{2}-\d{4}\.db$", RegexOptions.Compiled);

        /// <summary>
        /// Prepara Producción. Devuelve el aviso que debe enseñar el diseño (o null). Lanza
        /// <see cref="EnvironmentBootstrapException"/> si no se puede arrancar con seguridad; antes de lanzarla
        /// escribe <c>error-arranque.txt</c>.
        /// </summary>
        public static string? Run(string productionRoot, string devDatabasePath, string buildId)
        {
            var dataFolder = Path.Combine(productionRoot, "Data");
            var prodDb = Path.Combine(dataFolder, "financeapp.db");
            var autoFolder = Path.Combine(productionRoot, "Backups", "auto");
            string? notice = null;

            try
            {
                foreach (var sub in new[] { "Data", "IA", "Excel", "Cache", "Analisis", @"Backups\previa", @"Backups\auto", @"Backups\import" })
                {
                    Directory.CreateDirectory(Path.Combine(productionRoot, sub));
                }
            }
            catch (Exception ex)
            {
                throw Fail(productionRoot, "No se han podido crear las carpetas de Producción.", ex);
            }

            // Paso 2/3: la base de Producción no existe -> copia inicial
            if (!File.Exists(prodDb))
            {
                notice = PrepareFromDevelopment(productionRoot, devDatabasePath, prodDb);
            }

            // Paso 5: copia previa a actualizar (bloquea si falla)
            if (File.Exists(prodDb))
            {
                var buildFile = Path.Combine(dataFolder, "ultima-compilacion.txt");
                string? lastBuild = null;
                try { if (File.Exists(buildFile)) lastBuild = File.ReadAllText(buildFile).Trim(); } catch { }

                if (lastBuild != buildId && notice == null)
                {
                    var name = $"antes-de-actualizar-{DateTime.Now:yyyy-MM-dd-HHmm}.db";
                    try
                    {
                        BackupTo(prodDb, Path.Combine(autoFolder, name));
                    }
                    catch (Exception ex)
                    {
                        throw Fail(productionRoot, "No se ha podido hacer la copia de seguridad previa a actualizar. La app no arranca para no arriesgar tus datos.", ex);
                    }
                }

                // Paso 6: copia diaria (avisa si falla, no bloquea)
                var dailyName = $"financeapp-{DateTime.Now:yyyy-MM-dd}.db";
                var dailyPath = Path.Combine(autoFolder, dailyName);
                if (!File.Exists(dailyPath))
                {
                    try
                    {
                        BackupTo(prodDb, dailyPath);
                    }
                    catch (Exception ex)
                    {
                        WriteErrorFile(productionRoot, "No se ha podido hacer la copia diaria: " + ex.Message);
                        var msg = "No se ha podido hacer la copia de seguridad diaria. Consulta error-arranque.txt en la carpeta de Producción.";
                        notice = notice == null ? msg : notice + " " + msg;
                    }
                }

                // Paso 7: poda (solo Backups\auto y solo estos patrones)
                try
                {
                    Prune(autoFolder, DailyName, DailyBackupsToKeep);
                    Prune(autoFolder, PreUpdateName, PreUpdateBackupsToKeep);
                }
                catch
                {
                    // Una poda fallida no impide arrancar
                }
            }

            return notice;
        }

        /// <summary>Anota la compilación que ha abierto la base (se llama cuando los DatabaseSchemaUpgrader ya han terminado)</summary>
        public static void MarkBuildOpened(string productionRoot, string buildId)
        {
            try
            {
                File.WriteAllText(Path.Combine(productionRoot, "Data", "ultima-compilacion.txt"), buildId);
            }
            catch
            {
                // Si no se puede anotar, la siguiente vez se hará una copia previa de más: no es grave
            }
        }

        // -----------------------------------------------------------------
        // Copia inicial
        // -----------------------------------------------------------------

        private static string? PrepareFromDevelopment(string productionRoot, string devDatabasePath, string prodDb)
        {
            var marker = Path.Combine(productionRoot, "preparada.txt");
            var lockPath = Path.Combine(productionRoot, "preparando.lock");
            var tempDb = prodDb + ".copiando";

            FileStream? lockStream = null;
            try
            {
                lockStream = AcquireLock(lockPath);
                if (lockStream == null)
                {
                    // Otro arranque está copiando: si al terminar la base existe, seguimos sin copiar
                    if (File.Exists(prodDb)) return null;
                    throw Fail(productionRoot, "Otra instancia de la app está preparando Producción. Espera unos segundos y vuelve a abrirla.", null);
                }

                // Otro arranque pudo terminar mientras esperábamos el bloqueo
                if (File.Exists(prodDb)) return null;

                // 3.1 Marcador sin base: no se vuelve a copiar
                if (File.Exists(marker))
                {
                    throw Fail(productionRoot,
                        "Falta la base de datos de Producción (Data\\financeapp.db) y la carpeta ya se había preparado. " +
                        "No se vuelve a copiar de Desarrollo. Restaura una copia de Backups\\auto.", null);
                }

                // 3.2 Sin base de Desarrollo: se creará una base nueva en EnsureCreated
                if (!File.Exists(devDatabasePath)) return null;

                // 3.3 Resto de un intento anterior: es el único fichero que se borra
                if (File.Exists(tempDb)) File.Delete(tempDb);

                try
                {
                    // 3.4 Copia consistente
                    BackupDatabaseFile(devDatabasePath, tempDb);

                    // 3.5 Comprobación de integridad y de filas
                    VerifyCopy(devDatabasePath, tempDb);

                    // 3.6 Las carpetas de Excel e IA de Desarrollo no valen en Producción
                    ResetFolderSettings(tempDb);

                    // 3.7 Publicar la copia
                    SqliteConnection.ClearAllPools();
                    File.Move(tempDb, prodDb);
                    File.WriteAllText(marker, "Producción preparada el " +
                        DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) +
                        " a partir de la base de datos de Desarrollo." + Environment.NewLine);
                }
                catch (Exception ex)
                {
                    SqliteConnection.ClearAllPools();
                    try { if (File.Exists(tempDb)) File.Delete(tempDb); } catch { }
                    throw Fail(productionRoot, "No se ha podido preparar la base de datos de Producción. No se ha creado ninguna base y Desarrollo no se ha tocado.", ex);
                }

                return "Producción preparada: se ha copiado la base de datos de Desarrollo a la carpeta de Producción. " +
                       "Desde ahora los dos entornos son independientes. Las carpetas de Excel e IA se han restablecido a las de Producción.";
            }
            finally
            {
                if (lockStream != null)
                {
                    lockStream.Dispose();
                    try { File.Delete(lockPath); } catch { }
                }
            }
        }

        private static FileStream? AcquireLock(string lockPath)
        {
            for (int i = 0; i < 30; i++)
            {
                try
                {
                    return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException)
                {
                    Thread.Sleep(1000);
                }
            }
            return null;
        }

        private static void BackupDatabaseFile(string source, string destination)
        {
            using var src = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = source,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString());
            using var dst = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = destination,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString());
            src.Open();
            dst.Open();
            src.BackupDatabase(dst);
        }

        /// <summary>Copia consistente a un fichero final: escribe en un temporal y lo renombra para no dejar copias a medias</summary>
        private static void BackupTo(string source, string finalPath)
        {
            var tmp = finalPath + ".tmp";
            try
            {
                if (File.Exists(tmp)) File.Delete(tmp);
                BackupDatabaseFile(source, tmp);
                SqliteConnection.ClearAllPools();
                File.Move(tmp, finalPath);
            }
            catch
            {
                SqliteConnection.ClearAllPools();
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }

        private static void VerifyCopy(string source, string copy)
        {
            using var src = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = source,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString());
            using var dst = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = copy,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString());
            src.Open();
            dst.Open();

            using (var cmd = dst.CreateCommand())
            {
                cmd.CommandText = "PRAGMA integrity_check";
                var result = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("La comprobación de integridad de la copia no ha dado «ok».");
                }
            }

            var tables = new List<string>();
            using (var cmd = src.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
                using var reader = cmd.ExecuteReader();
                while (reader.Read()) tables.Add(reader.GetString(0));
            }

            foreach (var table in tables)
            {
                var quoted = "\"" + table.Replace("\"", "\"\"") + "\"";
                long a = Count(src, quoted);
                long b = Count(dst, quoted);
                if (a != b)
                {
                    throw new InvalidOperationException($"La tabla {table} tiene {a} filas en el origen y {b} en la copia.");
                }
            }
        }

        private static long Count(SqliteConnection connection, string quotedTable)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM " + quotedTable;
            return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static void ResetFolderSettings(string copy)
        {
            using var conn = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = copy,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false
            }.ToString());
            conn.Open();

            // Una BD antigua puede no tener aún AppSettings: en ese caso no hay nada que restablecer
            using (var check = conn.CreateCommand())
            {
                check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='AppSettings'";
                if (Convert.ToInt64(check.ExecuteScalar(), CultureInfo.InvariantCulture) == 0) return;
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE AppSettings SET TextValue = '' WHERE Key IN ('Excel.Folder','AiExport.Folder','Analysis.Folder')";
            cmd.ExecuteNonQuery();
        }

        // -----------------------------------------------------------------
        // Poda y errores
        // -----------------------------------------------------------------

        private static void Prune(string folder, Regex pattern, int keep)
        {
            var files = Directory.GetFiles(folder)
                .Where(f => pattern.IsMatch(Path.GetFileName(f)))
                .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
                .ToList();

            foreach (var old in files.Skip(keep))
            {
                File.Delete(old);
            }
        }

        private static EnvironmentBootstrapException Fail(string productionRoot, string message, Exception? ex)
        {
            var full = ex == null ? message : message + Environment.NewLine + "Detalle: " + ex.Message;
            WriteErrorFile(productionRoot, full);
            return new EnvironmentBootstrapException(full);
        }

        private static void WriteErrorFile(string productionRoot, string message)
        {
            try
            {
                Directory.CreateDirectory(productionRoot);
                File.WriteAllText(Path.Combine(productionRoot, "error-arranque.txt"),
                    DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) + Environment.NewLine + message + Environment.NewLine);
            }
            catch
            {
                // Si ni siquiera se puede escribir el motivo, el aviso de Windows lo enseña igualmente
            }
        }
    }
}
