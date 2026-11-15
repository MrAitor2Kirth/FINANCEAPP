using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IExcelFileService"/> (SPEC-20-03): un .xlsx es un ZIP con varios XML.
    /// Los textos se escriben como cadena en línea, así que un texto que empiece por «=» nunca es una fórmula.
    /// </summary>
    public class ExcelFileService : IExcelFileService
    {
        private const string MainNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string RelationshipsNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        // Una parte descomprimida no puede superar este tamaño: protege de un fichero dañado o malicioso
        private const long MaxPartSize = 100 * 1024 * 1024;

        private const int HeaderStyle = 1;
        private const int DateStyle = 2;
        private const int DateTimeStyle = 3;
        private const int MinColumnWidth = 10;
        private const int MaxColumnWidth = 45;
        private const int WidthSampleRows = 200;

        private static string BuildContentTypesXml(int sheetCount) =>
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
            string.Concat(Enumerable.Range(1, sheetCount).Select(i =>
                $"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")) +
            "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
            "</Types>";

        private const string RootRelationshipsXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
            "</Relationships>";

        private static string BuildWorkbookRelationshipsXml(int sheetCount) =>
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            string.Concat(Enumerable.Range(1, sheetCount).Select(i =>
                $"<Relationship Id=\"rId{i}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>")) +
            $"<Relationship Id=\"rId{sheetCount + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
            "</Relationships>";

        // Estilos: 0 general, 1 cabecera en negrita, 2 fecha, 3 fecha y hora
        private const string StylesXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"dd/mm/yyyy\"/><numFmt numFmtId=\"165\" formatCode=\"dd/mm/yyyy\\ hh:mm\"/></numFmts>" +
            "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
            "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"4\">" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
            "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "</cellXfs>" +
            "</styleSheet>";

        // ---------------------------------------------------------------- Escritura

        public byte[] Write(ExcelSheetContent sheet) => WriteWorkbook(new[] { sheet });

        public byte[] WriteWorkbook(IReadOnlyList<ExcelSheetContent> sheets)
        {
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
            {
                AddPart(zip, "[Content_Types].xml", BuildContentTypesXml(sheets.Count));
                AddPart(zip, "_rels/.rels", RootRelationshipsXml);
                AddPart(zip, "xl/workbook.xml", BuildWorkbookXml(sheets.Select(s => s.SheetName).ToList()));
                AddPart(zip, "xl/_rels/workbook.xml.rels", BuildWorkbookRelationshipsXml(sheets.Count));
                AddPart(zip, "xl/styles.xml", StylesXml);

                for (var index = 0; index < sheets.Count; index++)
                {
                    var entry = zip.CreateEntry($"xl/worksheets/sheet{index + 1}.xml", CompressionLevel.Optimal);
                    using var stream = entry.Open();
                    WriteSheet(stream, sheets[index]);
                }
            }

            return memory.ToArray();
        }

        private static void AddPart(ZipArchive zip, string path, string xml)
        {
            var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
            using var stream = entry.Open();
            var bytes = new UTF8Encoding(false).GetBytes(xml);
            stream.Write(bytes, 0, bytes.Length);
        }

        private static string BuildWorkbookXml(IReadOnlyList<string> sheetNames)
        {
            var sheets = string.Concat(sheetNames.Select((sheetName, index) =>
                $"<sheet name=\"{System.Security.SecurityElement.Escape(SanitizeSheetName(sheetName))}\" sheetId=\"{index + 1}\" r:id=\"rId{index + 1}\"/>"));
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   $"<workbook xmlns=\"{MainNamespace}\" xmlns:r=\"{RelationshipsNamespace}\">" +
                   $"<sheets>{sheets}</sheets>" +
                   "</workbook>";
        }

        private static string SanitizeSheetName(string name)
        {
            var clean = new string(name.Where(c => !"[]:*?/\\".Contains(c)).ToArray()).Trim();
            if (clean.Length == 0)
            {
                return "Datos";
            }

            return clean.Length <= 31 ? clean : clean[..31];
        }

        private static void WriteSheet(Stream stream, ExcelSheetContent sheet)
        {
            var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false) };
            using var writer = XmlWriter.Create(stream, settings);

            writer.WriteStartDocument(true);
            writer.WriteStartElement("worksheet", MainNamespace);

            WriteColumnWidths(writer, sheet);

            writer.WriteStartElement("sheetData", MainNamespace);

            writer.WriteStartElement("row", MainNamespace);
            writer.WriteAttributeString("r", "1");
            for (var i = 0; i < sheet.Headers.Count; i++)
            {
                WriteCell(writer, i, 1, sheet.Headers[i], HeaderStyle);
            }

            writer.WriteEndElement();

            for (var rowIndex = 0; rowIndex < sheet.Rows.Count; rowIndex++)
            {
                var rowNumber = rowIndex + 2;
                writer.WriteStartElement("row", MainNamespace);
                writer.WriteAttributeString("r", rowNumber.ToString(CultureInfo.InvariantCulture));

                var values = sheet.Rows[rowIndex];
                for (var column = 0; column < values.Length; column++)
                {
                    var dateStyle = sheet.DateTimeColumns.Contains(column) ? DateTimeStyle : DateStyle;
                    WriteCell(writer, column, rowNumber, values[column], dateStyle);
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndDocument();
        }

        private static void WriteColumnWidths(XmlWriter writer, ExcelSheetContent sheet)
        {
            writer.WriteStartElement("cols", MainNamespace);
            for (var column = 0; column < sheet.Headers.Count; column++)
            {
                var longest = sheet.Headers[column].Length;
                foreach (var row in sheet.Rows.Take(WidthSampleRows))
                {
                    if (column < row.Length && row[column] is string text && text.Length > longest)
                    {
                        longest = text.Length;
                    }
                }

                var width = Math.Clamp(longest + 3, MinColumnWidth, MaxColumnWidth).ToString(CultureInfo.InvariantCulture);
                var position = (column + 1).ToString(CultureInfo.InvariantCulture);
                writer.WriteStartElement("col", MainNamespace);
                writer.WriteAttributeString("min", position);
                writer.WriteAttributeString("max", position);
                writer.WriteAttributeString("width", width);
                writer.WriteAttributeString("customWidth", "1");
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        private static void WriteCell(XmlWriter writer, int column, int rowNumber, object? value, int style)
        {
            switch (value)
            {
                case null:
                    return;
                case string text when text.Length == 0:
                    return;
                case string text:
                    WriteTextCell(writer, column, rowNumber, text, style == HeaderStyle ? HeaderStyle : 0);
                    return;
                case DateTime date when date == default:
                    return;
                case DateTime date:
                    WriteNumberCell(writer, column, rowNumber, date.ToOADate().ToString("R", CultureInfo.InvariantCulture), style);
                    return;
                case decimal number:
                    WriteNumberCell(writer, column, rowNumber, number.ToString(CultureInfo.InvariantCulture), 0);
                    return;
                case int number:
                    WriteNumberCell(writer, column, rowNumber, number.ToString(CultureInfo.InvariantCulture), 0);
                    return;
                default:
                    WriteTextCell(writer, column, rowNumber, value.ToString() ?? string.Empty, 0);
                    return;
            }
        }

        private static void WriteNumberCell(XmlWriter writer, int column, int rowNumber, string number, int style)
        {
            writer.WriteStartElement("c", MainNamespace);
            writer.WriteAttributeString("r", CellReference(column, rowNumber));
            if (style != 0)
            {
                writer.WriteAttributeString("s", style.ToString(CultureInfo.InvariantCulture));
            }

            writer.WriteElementString("v", MainNamespace, number);
            writer.WriteEndElement();
        }

        private static void WriteTextCell(XmlWriter writer, int column, int rowNumber, string text, int style)
        {
            writer.WriteStartElement("c", MainNamespace);
            writer.WriteAttributeString("r", CellReference(column, rowNumber));
            writer.WriteAttributeString("t", "inlineStr");
            if (style != 0)
            {
                writer.WriteAttributeString("s", style.ToString(CultureInfo.InvariantCulture));
            }

            writer.WriteStartElement("is", MainNamespace);
            writer.WriteStartElement("t", MainNamespace);
            writer.WriteAttributeString("xml", "space", null, "preserve");
            writer.WriteString(RemoveInvalidXmlCharacters(text));
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        private static string RemoveInvalidXmlCharacters(string text)
        {
            var builder = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i]))
                {
                    builder.Append(text[i]).Append(text[i + 1]);
                    i++;
                }
                else if (XmlConvert.IsXmlChar(text[i]))
                {
                    builder.Append(text[i]);
                }
            }

            return builder.ToString();
        }

        private static string CellReference(int column, int rowNumber)
        {
            var letters = string.Empty;
            var value = column + 1;
            while (value > 0)
            {
                var remainder = (value - 1) % 26;
                letters = (char)('A' + remainder) + letters;
                value = (value - 1) / 26;
            }

            return letters + rowNumber.ToString(CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------------- Lectura

        public ExcelSheetData Read(byte[] content)
        {
            if (content.Length > IExcelFileService.MaxFileSize)
            {
                throw new ExcelFileException("El fichero supera el tamaño máximo de 10 MB.");
            }

            try
            {
                using var memory = new MemoryStream(content, writable: false);
                using var zip = new ZipArchive(memory, ZipArchiveMode.Read);

                var sheetPath = FindFirstSheetPath(zip);
                var sharedStrings = LoadSharedStrings(zip);
                var sheet = LoadPart(zip, sheetPath)
                    ?? throw new ExcelFileException("El fichero no contiene ninguna hoja.");

                return ParseSheet(sheet, sharedStrings);
            }
            catch (InvalidDataException)
            {
                throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");
            }
            catch (XmlException)
            {
                throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");
            }
        }

        public IReadOnlyDictionary<string, ExcelSheetData> ReadWorkbook(byte[] content)
        {
            if (content.Length > IExcelFileService.MaxFileSize)
            {
                throw new ExcelFileException("El fichero supera el tamaño máximo de 10 MB.");
            }

            try
            {
                using var memory = new MemoryStream(content, writable: false);
                using var zip = new ZipArchive(memory, ZipArchiveMode.Read);

                var workbook = LoadPart(zip, "xl/workbook.xml")
                    ?? throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");
                var relations = LoadPart(zip, "xl/_rels/workbook.xml.rels")
                    ?? throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");
                var sharedStrings = LoadSharedStrings(zip);

                var result = new Dictionary<string, ExcelSheetData>(StringComparer.OrdinalIgnoreCase);
                foreach (var sheetElement in workbook.Descendants().Where(e => e.Name.LocalName == "sheet"))
                {
                    var name = ((string?)sheetElement.Attribute("name") ?? string.Empty).Trim();
                    var relationId = sheetElement.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
                    var target = relations.Descendants()
                        .Where(e => e.Name.LocalName == "Relationship")
                        .FirstOrDefault(e => (string?)e.Attribute("Id") == relationId)
                        ?.Attribute("Target")?.Value;
                    if (target == null)
                    {
                        continue;
                    }

                    var part = LoadPart(zip, target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target);
                    if (part != null)
                    {
                        result[name] = ParseSheet(part, sharedStrings);
                    }
                }

                return result;
            }
            catch (InvalidDataException)
            {
                throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");
            }
            catch (XmlException)
            {
                throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");
            }
        }

        private static string FindFirstSheetPath(ZipArchive zip)
        {
            var workbook = LoadPart(zip, "xl/workbook.xml")
                ?? throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");

            var firstSheet = workbook.Descendants().FirstOrDefault(e => e.Name.LocalName == "sheet")
                ?? throw new ExcelFileException("El fichero no contiene ninguna hoja.");

            var relationId = firstSheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
            var relations = LoadPart(zip, "xl/_rels/workbook.xml.rels")
                ?? throw new ExcelFileException("El fichero no es un Excel .xlsx válido o está dañado.");

            var target = relations.Descendants()
                .Where(e => e.Name.LocalName == "Relationship")
                .FirstOrDefault(e => (string?)e.Attribute("Id") == relationId)
                ?.Attribute("Target")?.Value
                ?? throw new ExcelFileException("El fichero no contiene ninguna hoja.");

            return target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
        }

        private static List<string> LoadSharedStrings(ZipArchive zip)
        {
            var result = new List<string>();
            var document = LoadPart(zip, "xl/sharedStrings.xml");
            if (document?.Root == null)
            {
                return result;
            }

            foreach (var item in document.Root.Elements().Where(e => e.Name.LocalName == "si"))
            {
                result.Add(ReadRichText(item));
            }

            return result;
        }

        // Une los tramos de texto de una celda y descarta las guías fonéticas
        private static string ReadRichText(XElement element)
        {
            return string.Concat(element.Descendants()
                .Where(e => e.Name.LocalName == "t" && e.Parent?.Name.LocalName != "rPh")
                .Select(e => e.Value));
        }

        private static XDocument? LoadPart(ZipArchive zip, string path)
        {
            var entry = zip.GetEntry(path);
            if (entry == null)
            {
                return null;
            }

            if (entry.Length > MaxPartSize)
            {
                throw new ExcelFileException("El contenido del fichero es demasiado grande.");
            }

            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream, settings);
            return XDocument.Load(reader);
        }

        private static ExcelSheetData ParseSheet(XDocument document, List<string> sharedStrings)
        {
            var result = new ExcelSheetData();
            var sheetData = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "sheetData");
            if (sheetData == null)
            {
                return result;
            }

            var nextRowNumber = 1;
            foreach (var rowElement in sheetData.Elements().Where(e => e.Name.LocalName == "row"))
            {
                var rowNumber = int.TryParse((string?)rowElement.Attribute("r"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : nextRowNumber;
                nextRowNumber = rowNumber + 1;

                var row = new ExcelRowData { RowNumber = rowNumber };
                var nextColumn = 0;
                foreach (var cellElement in rowElement.Elements().Where(e => e.Name.LocalName == "c"))
                {
                    var column = ColumnIndex((string?)cellElement.Attribute("r")) ?? nextColumn;
                    nextColumn = column + 1;

                    var cell = ReadCell(cellElement, sharedStrings);
                    if (cell != null)
                    {
                        row.Cells[column] = cell;
                    }
                }

                result.Rows.Add(row);
            }

            return result;
        }

        private static ExcelCell? ReadCell(XElement cell, List<string> sharedStrings)
        {
            var type = (string?)cell.Attribute("t");
            var value = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value;

            switch (type)
            {
                case "s":
                    return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
                           && index >= 0 && index < sharedStrings.Count
                        ? new ExcelCell(sharedStrings[index], ExcelCellKind.Text)
                        : null;
                case "inlineStr":
                    var inline = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "is");
                    return inline == null ? null : new ExcelCell(ReadRichText(inline), ExcelCellKind.Text);
                case "str":
                case "d":
                    return value == null ? null : new ExcelCell(value, ExcelCellKind.Text);
                case "b":
                    return value == null ? null : new ExcelCell(value, ExcelCellKind.Boolean);
                case "e":
                    return new ExcelCell(value ?? "#ERROR", ExcelCellKind.Error);
                default:
                    return value == null ? null : new ExcelCell(value, ExcelCellKind.Number);
            }
        }

        private static int? ColumnIndex(string? reference)
        {
            if (string.IsNullOrEmpty(reference))
            {
                return null;
            }

            var result = 0;
            var letters = 0;
            foreach (var character in reference)
            {
                if (!char.IsAsciiLetter(character))
                {
                    break;
                }

                result = result * 26 + (char.ToUpperInvariant(character) - 'A' + 1);
                letters++;
            }

            return letters == 0 ? null : result - 1;
        }
    }
}
