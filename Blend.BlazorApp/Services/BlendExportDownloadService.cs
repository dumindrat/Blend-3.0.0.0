using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Blend.BusinessService.BlendCreation;
using Blend.DataService.BlendCreation;

namespace Blend.BlazorApp.Services;

public enum BlendDownloadKind { Excel, StraightLinesText, BlendBalancesText }

public sealed record BlendDownloadFile(string FileName, string ContentType, byte[] Content);

public interface IBlendExportDownloadService
{
    BlendDownloadFile Generate(int blendId, string blendNo, BlendDownloadKind kind);
}

public sealed class BlendExportDownloadService(IBlendCreationService blends) : IBlendExportDownloadService
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string TextContentType = "text/plain; charset=utf-8";

    public BlendDownloadFile Generate(int blendId, string blendNo, BlendDownloadKind kind)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blendId);
        ArgumentException.ThrowIfNullOrWhiteSpace(blendNo);
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        var safeName = SafeFileName(blendNo);
        return kind switch
        {
            BlendDownloadKind.Excel => new($"{safeName}.xlsx", ExcelContentType, GenerateExcel(blends.GetBlendExportStraightLines(blendId), blends.GetBlendExportBalances(blendId))),
            BlendDownloadKind.StraightLinesText => new($"{safeName}-SL.txt", TextContentType, GenerateStraightLineText(blends.GetBlendExportStraightLines(blendId))),
            BlendDownloadKind.BlendBalancesText => new($"{safeName}-BL.txt", TextContentType, GenerateBlendBalanceText(blends.GetBlendExportBalances(blendId))),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private static byte[] GenerateExcel(IReadOnlyList<BlendExportStraightLineRecord> straightLineData, IReadOnlyList<BlendExportBalanceRecord> balanceData)
    {
        var straightLines = new List<object?[]>
        {
            new object?[] { "Date of sale", "Sale Code", "Br Code", "Lot No", "Inv No", "Garden Mark", "Grade", "Rate per KG", "Quantity in KG", "Total Value" }
        };
        straightLines.AddRange(straightLineData.Select(item => new object?[]
        {
            item.SaleDate, NumberOrText(item.SaleCode), item.BrokerCode, item.LotNo, item.Invoice,
            item.GardenMark, item.Grade, NumberOrText(item.Rate), NumberOrText(item.Qty), NumberOrText(item.Value)
        }));

        var balances = new List<object?[]>
        {
            new object?[] { "Date of Blend", "Blend No", "Blend Balance", "Blend Gain", "Blend Avg per KG" }
        };
        balances.AddRange(balanceData.Select(item => new object?[]
        {
            item.ClosedDate, item.BlendNo, NumberOrText(item.BB), NumberOrText(item.BG), NumberOrText(item.ClosedRate)
        }));
        return BuildWorkbook([("SL", straightLines), ("BL", balances)]);
    }

    private static byte[] GenerateStraightLineText(IReadOnlyList<BlendExportStraightLineRecord> rows)
    {
        var lines = new List<string> { "Date of sale\tSale Code\tBr Code\tLot No\tInv No\tGarden Mark\tGrade\tRate per KG\tQuantity in KG\tTotal Value" };
        lines.AddRange(rows.Select(item => string.Join('\t', new[]
        {
            item.SaleDate, item.SaleCode, item.BrokerCode, item.LotNo, item.Invoice,
            item.GardenMark, item.Grade, item.Rate, item.Qty, item.Value
        }.Select(CleanField))));
        return new UTF8Encoding(false).GetBytes(string.Join("\r\n", lines) + "\r\n");
    }

    private static byte[] GenerateBlendBalanceText(IReadOnlyList<BlendExportBalanceRecord> rows)
    {
        var lines = new List<string> { "Date of Blend\tBlend No\tBlend Balance\tBlend Gain\tBlend Avg per KG" };
        lines.AddRange(rows.Select(item => string.Join('\t', new[]
        {
            item.ClosedDate, item.BlendNo, item.BB, item.BG, item.ClosedRate
        }.Select(CleanField))));
        return new UTF8Encoding(false).GetBytes(string.Join("\r\n", lines) + "\r\n");
    }

    private static byte[] BuildWorkbook(IReadOnlyList<(string Name, IReadOnlyList<object?[]> Rows)> sheets)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddXmlEntry(archive, "[Content_Types].xml", writer =>
            {
                writer.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
                WriteElement(writer, "Default", "http://schemas.openxmlformats.org/package/2006/content-types", ("Extension", "rels"), ("ContentType", "application/vnd.openxmlformats-package.relationships+xml"));
                WriteElement(writer, "Default", "http://schemas.openxmlformats.org/package/2006/content-types", ("Extension", "xml"), ("ContentType", "application/xml"));
                WriteElement(writer, "Override", "http://schemas.openxmlformats.org/package/2006/content-types", ("PartName", "/xl/workbook.xml"), ("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"));
                for (var index = 0; index < sheets.Count; index++)
                    WriteElement(writer, "Override", "http://schemas.openxmlformats.org/package/2006/content-types", ("PartName", $"/xl/worksheets/sheet{index + 1}.xml"), ("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"));
                writer.WriteEndElement();
            });
            AddXmlEntry(archive, "_rels/.rels", writer =>
            {
                writer.WriteStartElement("Relationships", "http://schemas.openxmlformats.org/package/2006/relationships");
                WriteElement(writer, "Relationship", "http://schemas.openxmlformats.org/package/2006/relationships", ("Id", "rId1"), ("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"), ("Target", "xl/workbook.xml"));
                writer.WriteEndElement();
            });
            AddXmlEntry(archive, "xl/workbook.xml", writer =>
            {
                writer.WriteStartElement("workbook", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");
                writer.WriteAttributeString("xmlns", "r", null, "http://schemas.openxmlformats.org/officeDocument/2006/relationships");
                writer.WriteStartElement("sheets", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");
                for (var index = 0; index < sheets.Count; index++)
                    WriteElement(writer, "sheet", "http://schemas.openxmlformats.org/spreadsheetml/2006/main", ("name", sheets[index].Name), ("sheetId", (index + 1).ToString(CultureInfo.InvariantCulture)), ("r:id", $"rId{index + 1}"));
                writer.WriteEndElement();
                writer.WriteEndElement();
            });
            AddXmlEntry(archive, "xl/_rels/workbook.xml.rels", writer =>
            {
                writer.WriteStartElement("Relationships", "http://schemas.openxmlformats.org/package/2006/relationships");
                for (var index = 0; index < sheets.Count; index++)
                    WriteElement(writer, "Relationship", "http://schemas.openxmlformats.org/package/2006/relationships", ("Id", $"rId{index + 1}"), ("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"), ("Target", $"worksheets/sheet{index + 1}.xml"));
                writer.WriteEndElement();
            });
            for (var index = 0; index < sheets.Count; index++)
            {
                var rows = sheets[index].Rows;
                AddXmlEntry(archive, $"xl/worksheets/sheet{index + 1}.xml", writer => WriteWorksheet(writer, rows));
            }
        }
        return stream.ToArray();
    }

    private static void WriteWorksheet(XmlWriter writer, IReadOnlyList<object?[]> rows)
    {
        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        writer.WriteStartElement("worksheet", ns);
        writer.WriteStartElement("sheetData", ns);
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            writer.WriteStartElement("row", ns);
            writer.WriteAttributeString("r", (rowIndex + 1).ToString(CultureInfo.InvariantCulture));
            for (var columnIndex = 0; columnIndex < rows[rowIndex].Length; columnIndex++)
            {
                var value = rows[rowIndex][columnIndex];
                if (value is null) continue;
                writer.WriteStartElement("c", ns);
                writer.WriteAttributeString("r", ExcelColumn(columnIndex) + (rowIndex + 1).ToString(CultureInfo.InvariantCulture));
                if (value is decimal number) writer.WriteElementString("v", ns, number.ToString(CultureInfo.InvariantCulture));
                else
                {
                    writer.WriteAttributeString("t", "inlineStr");
                    writer.WriteStartElement("is", ns);
                    writer.WriteElementString("t", ns, Convert.ToString(value, CultureInfo.InvariantCulture));
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
        }
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static object? NumberOrText(string? value) => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : value;
    private static string CleanField(string? value) => (value ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    private static string SafeFileName(string value)
    {
        var safe = new string(value.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-').ToArray()).Trim('-');
        return string.IsNullOrWhiteSpace(safe) ? "blend" : safe;
    }

    private static string ExcelColumn(int index)
    {
        var column = string.Empty;
        for (var value = index + 1; value > 0; value = (value - 1) / 26) column = (char)('A' + (value - 1) % 26) + column;
        return column;
    }

    private static void AddXmlEntry(ZipArchive archive, string name, Action<XmlWriter> write)
    {
        using var stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open();
        using var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = false });
        writer.WriteStartDocument();
        write(writer);
        writer.WriteEndDocument();
    }

    private static void WriteElement(XmlWriter writer, string name, string ns, params (string Name, string Value)[] attributes)
    {
        writer.WriteStartElement(name, ns);
        foreach (var (attribute, value) in attributes)
        {
            if (attribute == "r:id") writer.WriteAttributeString("r", "id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships", value);
            else writer.WriteAttributeString(attribute, value);
        }
        writer.WriteEndElement();
    }
}
