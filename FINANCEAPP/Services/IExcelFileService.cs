namespace FINANCEAPP.Services
{
    /// <summary>
    /// Escribe y lee ficheros .xlsx con lo que trae .NET, sin paquetes (SPEC-20-03). No conoce el negocio.
    /// </summary>
    public interface IExcelFileService
    {
        /// <summary>Tamaño máximo del fichero que se acepta al leer: 10 MB</summary>
        const long MaxFileSize = 10 * 1024 * 1024;

        /// <summary>Genera un .xlsx con una hoja y la cabecera en negrita</summary>
        byte[] Write(ExcelSheetContent sheet);

        /// <summary>Genera un .xlsx con varias hojas, en el orden dado (SPEC-22-02, RF-9)</summary>
        byte[] WriteWorkbook(IReadOnlyList<ExcelSheetContent> sheets);

        /// <summary>
        /// Lee la primera hoja de un .xlsx. Lanza <see cref="ExcelFileException"/> con un mensaje en español si el fichero no es válido.
        /// </summary>
        ExcelSheetData Read(byte[] content);

        /// <summary>
        /// Lee todas las hojas de un .xlsx por su nombre, sin distinguir mayúsculas (SPEC-22-02, RF-9). Lanza
        /// <see cref="ExcelFileException"/> con un mensaje en español si el fichero no es válido.
        /// </summary>
        IReadOnlyDictionary<string, ExcelSheetData> ReadWorkbook(byte[] content);
    }

    /// <summary>Fichero que no se puede leer; el mensaje es apto para el usuario</summary>
    public class ExcelFileException : Exception
    {
        public ExcelFileException(string message) : base(message)
        {
        }
    }

    /// <summary>Tipo de una columna del fichero</summary>
    public enum ExcelValueType
    {
        Text,
        Integer,
        Number,
        Date,
        DateTime
    }

    /// <summary>Datos para escribir una hoja</summary>
    public class ExcelSheetContent
    {
        public string SheetName { get; init; } = "Datos";

        public IReadOnlyList<string> Headers { get; init; } = Array.Empty<string>();

        /// <summary>Valores por fila, en el orden de las cabeceras: string, decimal, int o DateTime; null deja la celda vacía</summary>
        public IReadOnlyList<object?[]> Rows { get; init; } = Array.Empty<object?[]>();

        /// <summary>Columnas con fecha y hora; el resto de fechas se muestran sin hora</summary>
        public IReadOnlySet<int> DateTimeColumns { get; init; } = new HashSet<int>();
    }

    /// <summary>Clase de contenido de una celda leída</summary>
    public enum ExcelCellKind
    {
        Text,
        Number,
        Boolean,
        Error
    }

    /// <summary>Celda leída: un número conserva su texto invariante</summary>
    public record ExcelCell(string Text, ExcelCellKind Kind);

    /// <summary>Fila leída, con su número en la hoja y sus celdas por índice de columna (0 = A)</summary>
    public class ExcelRowData
    {
        public int RowNumber { get; init; }

        public Dictionary<int, ExcelCell> Cells { get; } = new();

        public bool IsEmpty => Cells.Values.All(c => string.IsNullOrWhiteSpace(c.Text));
    }

    /// <summary>Hoja leída</summary>
    public class ExcelSheetData
    {
        public List<ExcelRowData> Rows { get; } = new();
    }
}
