using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using DojoMaster.Services.Abstractions;

namespace DojoMaster.Infrastructure.Excel;

public sealed class MinimalXlsxWorkbookService : IExcelWorkbookService
{
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypesNs = "http://schemas.openxmlformats.org/package/2006/content-types";

    public byte[] BuildWorkbook(IReadOnlyList<ExcelSheetData> sheets)
    {
        if (sheets.Count == 0)
        {
            throw new InvalidOperationException("Workbook must contain at least one sheet.");
        }

        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteXmlEntry(archive, "[Content_Types].xml", BuildContentTypesXml(sheets.Count));
            WriteXmlEntry(archive, "_rels/.rels", BuildRootRelsXml());
            WriteXmlEntry(archive, "xl/workbook.xml", BuildWorkbookXml(sheets));
            WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRelsXml(sheets.Count));

            for (var i = 0; i < sheets.Count; i++)
            {
                WriteXmlEntry(archive, $"xl/worksheets/sheet{i + 1}.xml", BuildWorksheetXml(sheets[i].Rows));
            }
        }

        return ms.ToArray();
    }

    public IReadOnlyList<IReadOnlyList<string>> ReadFirstSheetRows(Stream xlsxStream)
    {
        try
        {
            using var archive = new ZipArchive(xlsxStream, ZipArchiveMode.Read, leaveOpen: true);

            var sharedStrings = ReadSharedStrings(archive);
            var sheetEntry = archive.GetEntry("xl/worksheets/sheet1.xml")
                ?? archive.Entries.FirstOrDefault(e =>
                    e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase)
                    && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("Worksheet not found in .xlsx archive.");

            using var sheetStream = sheetEntry.Open();
            var doc = XDocument.Load(sheetStream);
            var sheetData = doc.Root?.Element(MainNs + "sheetData");
            if (sheetData is null)
            {
                return [];
            }

            var result = new List<IReadOnlyList<string>>();
            foreach (var rowEl in sheetData.Elements(MainNs + "row"))
            {
                var rowValues = new List<string>();
                var currentCol = 0;

                foreach (var cellEl in rowEl.Elements(MainNs + "c"))
                {
                    var cellRef = cellEl.Attribute("r")?.Value;
                    var targetCol = !string.IsNullOrEmpty(cellRef)
                        ? ColumnIndexFromCellRef(cellRef)
                        : currentCol;

                    while (rowValues.Count < targetCol)
                    {
                        rowValues.Add(string.Empty);
                    }

                    rowValues.Add(ReadCellValue(cellEl, sharedStrings));
                    currentCol = rowValues.Count;
                }

                result.Add(rowValues);
            }

            return result;
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException or ArgumentOutOfRangeException or EndOfStreamException)
        {
            throw new InvalidDataException("Arquivo Excel (.xlsx) inválido ou corrompido.", ex);
        }
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
        {
            return [];
        }

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        var list = new List<string>();
        foreach (var si in doc.Root?.Elements(MainNs + "si") ?? [])
        {
            var sb = new StringBuilder();
            foreach (var t in si.Descendants(MainNs + "t"))
            {
                sb.Append(t.Value);
            }

            list.Add(sb.ToString());
        }

        return list;
    }

    private static string ReadCellValue(XElement cellEl, List<string> sharedStrings)
    {
        var cellType = cellEl.Attribute("t")?.Value;
        if (string.Equals(cellType, "inlineStr", StringComparison.Ordinal))
        {
            var sb = new StringBuilder();
            foreach (var t in cellEl.Descendants(MainNs + "t"))
            {
                sb.Append(t.Value);
            }

            return sb.ToString();
        }

        var rawVal = cellEl.Element(MainNs + "v")?.Value ?? string.Empty;
        if (string.Equals(cellType, "s", StringComparison.Ordinal)
            && int.TryParse(rawVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx)
            && idx >= 0
            && idx < sharedStrings.Count)
        {
            return sharedStrings[idx];
        }

        return rawVal;
    }

    private static int ColumnIndexFromCellRef(string cellRef)
    {
        var index = 0;
        foreach (var c in cellRef)
        {
            if (char.IsLetter(c))
            {
                index = (index * 26) + (char.ToUpperInvariant(c) - 'A' + 1);
            }
            else
            {
                break;
            }
        }

        return Math.Max(0, index - 1);
    }

    private static string ColumnNameFromIndex(int zeroBasedIndex)
    {
        var dividend = zeroBasedIndex + 1;
        var sb = new StringBuilder();
        while (dividend > 0)
        {
            var modulo = (dividend - 1) % 26;
            sb.Insert(0, (char)('A' + modulo));
            dividend = (dividend - modulo) / 26;
        }

        return sb.ToString();
    }

    private static XDocument BuildContentTypesXml(int sheetCount)
    {
        var root = new XElement(ContentTypesNs + "Types",
            new XElement(ContentTypesNs + "Default",
                new XAttribute("Extension", "rels"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
            new XElement(ContentTypesNs + "Default",
                new XAttribute("Extension", "xml"),
                new XAttribute("ContentType", "application/xml")),
            new XElement(ContentTypesNs + "Override",
                new XAttribute("PartName", "/xl/workbook.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")));

        for (var i = 1; i <= sheetCount; i++)
        {
            root.Add(new XElement(ContentTypesNs + "Override",
                new XAttribute("PartName", $"/xl/worksheets/sheet{i}.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")));
        }

        return new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root);
    }

    private static XDocument BuildRootRelsXml() =>
        new(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(PkgRelNs + "Relationships",
                new XElement(PkgRelNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "xl/workbook.xml"))));

    private static XDocument BuildWorkbookXml(IReadOnlyList<ExcelSheetData> sheets)
    {
        var sheetsEl = new XElement(MainNs + "sheets");
        for (var i = 0; i < sheets.Count; i++)
        {
            sheetsEl.Add(new XElement(MainNs + "sheet",
                new XAttribute("name", sheets[i].Name),
                new XAttribute("sheetId", (i + 1).ToString(CultureInfo.InvariantCulture)),
                new XAttribute(RelNs + "id", $"rId{i + 1}")));
        }

        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", RelNs.NamespaceName),
                sheetsEl));
    }

    private static XDocument BuildWorkbookRelsXml(int sheetCount)
    {
        var root = new XElement(PkgRelNs + "Relationships");
        for (var i = 1; i <= sheetCount; i++)
        {
            root.Add(new XElement(PkgRelNs + "Relationship",
                new XAttribute("Id", $"rId{i}"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                new XAttribute("Target", $"worksheets/sheet{i}.xml")));
        }

        return new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root);
    }

    private static XDocument BuildWorksheetXml(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var sheetData = new XElement(MainNs + "sheetData");
        for (var r = 0; r < rows.Count; r++)
        {
            var rowNum = r + 1;
            var rowEl = new XElement(MainNs + "row", new XAttribute("r", rowNum));
            var cols = rows[r];
            for (var c = 0; c < cols.Count; c++)
            {
                var cellRef = $"{ColumnNameFromIndex(c)}{rowNum}";
                var text = cols[c] ?? string.Empty;
                rowEl.Add(new XElement(MainNs + "c",
                    new XAttribute("r", cellRef),
                    new XAttribute("t", "inlineStr"),
                    new XElement(MainNs + "is",
                        new XElement(MainNs + "t", text))));
            }

            sheetData.Add(rowEl);
        }

        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "worksheet", sheetData));
    }

    private static void WriteXmlEntry(ZipArchive archive, string entryPath, XDocument doc)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        doc.Save(writer);
    }
}
