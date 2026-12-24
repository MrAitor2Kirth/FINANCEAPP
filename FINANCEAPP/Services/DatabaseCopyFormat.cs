using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Formato del fichero <c>.fabk</c> con la copia cifrada de la base (SPEC-27-01, plan §2):
    /// identificador, versión, cabecera JSON sin cifrar (fecha, versión de la app, tablas y columnas), sal, IV,
    /// base comprimida con GZip y cifrada con AES-256-CBC, y un HMAC-SHA256 de todo lo anterior.
    /// Las claves salen de la contraseña con PBKDF2-SHA256. Sin paquetes: solo <c>System.Security.Cryptography</c>.
    /// </summary>
    public static class DatabaseCopyFormat
    {
        /// <summary>Extensión de los ficheros de copia</summary>
        public const string Extension = ".fabk";

        /// <summary>Longitud mínima de la contraseña</summary>
        public const int MinPasswordLength = 8;

        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("FINANCEAPP-COPY\0");
        private const byte FormatVersion = 1;
        private const int Iterations = 600_000;
        private const int SaltLength = 16;
        private const int IvLength = 16;
        private const int MacLength = 32;
        private const int MaxHeaderLength = 1024 * 1024;

        /// <summary>Cifra la base (los bytes del fichero SQLite) con la contraseña y la cabecera dada</summary>
        public static byte[] Write(byte[] database, string password, DatabaseCopyHeader header)
        {
            var headerBytes = JsonSerializer.SerializeToUtf8Bytes(header, DatabaseCopyJsonContext.Default.DatabaseCopyHeader);
            var salt = RandomNumberGenerator.GetBytes(SaltLength);
            var iv = RandomNumberGenerator.GetBytes(IvLength);
            var (encryptionKey, macKey) = DeriveKeys(password, salt);

            byte[] cipher;
            using (var aes = Aes.Create())
            {
                aes.Key = encryptionKey;
                cipher = aes.EncryptCbc(Compress(database), iv, PaddingMode.PKCS7);
            }

            using var output = new MemoryStream();
            output.Write(Magic);
            output.WriteByte(FormatVersion);
            output.Write(BitConverter.GetBytes(headerBytes.Length));
            output.Write(headerBytes);
            output.Write(salt);
            output.Write(iv);
            output.Write(cipher);

            var mac = HMACSHA256.HashData(macKey, output.ToArray());
            output.Write(mac);
            return output.ToArray();
        }

        /// <summary>
        /// Lee la cabecera sin la contraseña. Devuelve null y el motivo si el fichero no es una copia de FINANCEAPP.
        /// </summary>
        public static DatabaseCopyHeader? ReadHeader(byte[] file, out string? error)
        {
            error = null;
            if (!TryParse(file, out var parts))
            {
                error = "Este fichero no es una copia de FINANCEAPP.";
                return null;
            }

            if (parts.Version != FormatVersion)
            {
                error = "Esta copia se hizo con una versión de la app que este móvil no sabe abrir. Actualiza la app.";
                return null;
            }

            try
            {
                var header = JsonSerializer.Deserialize(parts.Header, DatabaseCopyJsonContext.Default.DatabaseCopyHeader);
                if (header == null)
                {
                    error = "Este fichero no es una copia de FINANCEAPP.";
                }

                return header;
            }
            catch (JsonException)
            {
                error = "Este fichero no es una copia de FINANCEAPP.";
                return null;
            }
        }

        /// <summary>
        /// Comprueba el HMAC con la contraseña y devuelve la base descifrada, o null si la contraseña no es correcta o
        /// el fichero está dañado (se comprueba antes de descifrar nada)
        /// </summary>
        public static byte[]? Read(byte[] file, string password)
        {
            if (!TryParse(file, out var parts) || parts.Version != FormatVersion)
            {
                return null;
            }

            var (encryptionKey, macKey) = DeriveKeys(password, parts.Salt);
            var expected = HMACSHA256.HashData(macKey, file.AsSpan(0, file.Length - MacLength));
            if (!CryptographicOperations.FixedTimeEquals(expected, file.AsSpan(file.Length - MacLength)))
            {
                return null;
            }

            try
            {
                using var aes = Aes.Create();
                aes.Key = encryptionKey;
                return Decompress(aes.DecryptCbc(parts.Cipher, parts.Iv, PaddingMode.PKCS7));
            }
            catch (Exception ex) when (ex is CryptographicException or InvalidDataException)
            {
                return null;
            }
        }

        private static (byte[] EncryptionKey, byte[] MacKey) DeriveKeys(string password, byte[] salt)
        {
            var keys = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 64);
            return (keys[..32], keys[32..]);
        }

        private static byte[] Compress(byte[] data)
        {
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                gzip.Write(data);
            }

            return output.ToArray();
        }

        private static byte[] Decompress(byte[] data)
        {
            using var input = new MemoryStream(data);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }

        private static bool TryParse(byte[] file, out Parts parts)
        {
            parts = default;
            var fixedLength = Magic.Length + 1 + 4;
            if (file.Length < fixedLength + SaltLength + IvLength + MacLength || !file.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            {
                return false;
            }

            var version = file[Magic.Length];
            var headerLength = BitConverter.ToInt32(file, Magic.Length + 1);
            var cipherStart = fixedLength + headerLength + SaltLength + IvLength;
            var cipherLength = file.Length - MacLength - cipherStart;
            if (headerLength <= 0 || headerLength > MaxHeaderLength || cipherLength <= 0)
            {
                return false;
            }

            parts = new Parts(
                version,
                file[fixedLength..(fixedLength + headerLength)],
                file[(fixedLength + headerLength)..(fixedLength + headerLength + SaltLength)],
                file[(fixedLength + headerLength + SaltLength)..cipherStart],
                file[cipherStart..(cipherStart + cipherLength)]);
            return true;
        }

        private readonly record struct Parts(byte Version, byte[] Header, byte[] Salt, byte[] Iv, byte[] Cipher);
    }

    /// <summary>
    /// Cabecera sin cifrar de la copia: solo lo necesario para reconocerla y avisar de la versión. Nunca importes ni
    /// nombres.
    /// </summary>
    public class DatabaseCopyHeader
    {
        /// <summary>Fecha y hora de la copia (hora local del equipo que la hizo)</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>Versión de la app que hizo la copia</summary>
        public string AppVersion { get; set; } = string.Empty;

        /// <summary>Tablas de la copia con sus columnas, para avisar si el móvil no conoce alguna</summary>
        public Dictionary<string, List<string>> Tables { get; set; } = new();

        /// <summary>Quién hizo la copia: «PC» o «Móvil» (cambio 13/12/2026, RF-16; vacío en las copias anteriores)</summary>
        public string? Origin { get; set; }

        /// <summary>
        /// En una copia del móvil, fecha de la copia del PC que tenía importada: los cambios del PC posteriores se
        /// pierden al importarla en el PC (RF-16). Vacía si el móvil no había importado ninguna o en copias anteriores.
        /// </summary>
        public DateTime? BasedOnCopyAt { get; set; }
    }

    /// <summary>Valores literales de <see cref="DatabaseCopyHeader.Origin"/></summary>
    public static class DatabaseCopyOrigin
    {
        public const string Pc = "PC";
        public const string Mobile = "Móvil";
    }

    // Serialización generada al compilar: la versión de Android recorta el código y la reflexión podría fallar
    [JsonSerializable(typeof(DatabaseCopyHeader))]
    internal partial class DatabaseCopyJsonContext : JsonSerializerContext
    {
    }
}
