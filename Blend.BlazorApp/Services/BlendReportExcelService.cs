using System.Globalization;
using System.IO.Compression;
using System.Xml;
using Blend.BlazorApp.Authentication;
using Blend.BusinessService.Reports.Blend;

namespace Blend.BlazorApp.Services;

public sealed class BlendReportExcelService
{
    private const string Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    public byte[] GenerateBlendSheet(string? companyName, BlendSheetParam header, IReadOnlyList<BlendSheet> rows, decimal? closedRate, string printedBy, DateTimeOffset printedAt, string dateFormat, bool withValues)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentException.ThrowIfNullOrWhiteSpace(printedBy);
        if (rows.Count == 0) throw new ArgumentException("The blend sheet contains no data.", nameof(rows));
        if (!CompanyDateFormats.IsSupported(dateFormat)) throw new ArgumentOutOfRangeException(nameof(dateFormat));

        var summary = BlendSheetSummary.Create(header, rows, closedRate);
        var sheet = new List<object?[]>
        {
            new object?[] { $"Blend Sheet - {companyName}" },
            new object?[] { "Blend no", header.BlendNo, "Contract", header.ContractName, "Standard", header.StandardName },
            new object?[] { "Completion", CompanyDateFormats.Format(header.DateOfCompletion, dateFormat), "Export qty", header.ExportQty, "Status", header.IsClosed ? "Closed" : header.TrialVersion },
            new object?[] { "BG", summary.Gain, "BB", summary.BlendBalance, "BL", summary.Loss },
        };
        if (withValues) sheet.Add(["Average price", summary.AveragePrice]);
        sheet.Add([]);
        var headings = withValues
            ? new object?[] { "Type", "Item", "Lot", "Invoice", "Sale", "Garden Mark", "Grade", "Standard", "Packs", "Net Weight", "Qty", "Rate", "Value" }
            : new object?[] { "Type", "Item", "Lot", "Invoice", "Sale", "Garden Mark", "Grade", "Standard", "Packs", "Net Weight", "Qty" };
        sheet.Add(headings);
        foreach (var row in rows.OrderBy(item => item.ItemType))
        {
            var cells = new List<object?>
            {
                row.ItemType == 1 ? "Line" : "Blend balance", row.ItemName, row.LotNo, row.Invoice,
                $"{row.SaleCode} {CompanyDateFormats.Format(row.SaleDate, dateFormat)}".Trim(),
                row.GardenMark, row.Grade, row.Standard, row.Packs, row.NetWeight, row.Qty
            };
            if (withValues) { cells.Add(row.Rate); cells.Add(row.Value); }
            sheet.Add([.. cells]);
        }
        sheet.Add([]);
        sheet.Add(["Total line qty", summary.LineQty]);
        sheet.Add(["Total balance qty", summary.BalanceQty]);
        if (withValues)
        {
            sheet.Add(["Total line value", summary.LineValue]);
            sheet.Add(["Total balance value", summary.BalanceValue]);
        }
        sheet.Add([]);
        sheet.Add(["Printed by", printedBy]);
        sheet.Add(["Printed at (UTC)", printedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)]);
        return Build(sheet);
    }

    private static byte[] Build(IReadOnlyList<object?[]> rows)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(archive, "[Content_Types].xml", """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>""");
            AddEntry(archive, "_rels/.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            AddEntry(archive, "xl/workbook.xml", """<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Blend Sheet" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            AddEntry(archive, "xl/_rels/workbook.xml.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>""");
            var entry = archive.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Optimal);
            using var entryStream = entry.Open();
            using var writer = XmlWriter.Create(entryStream, new XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false), CloseOutput = false });
            writer.WriteStartDocument();
            writer.WriteStartElement("worksheet", Ns);
            writer.WriteStartElement("sheetData", Ns);
            for (var r = 0; r < rows.Count; r++)
            {
                writer.WriteStartElement("row", Ns);
                writer.WriteAttributeString("r", (r + 1).ToString(CultureInfo.InvariantCulture));
                for (var c = 0; c < rows[r].Length; c++)
                {
                    var value = rows[r][c];
                    if (value is null) continue;
                    writer.WriteStartElement("c", Ns);
                    writer.WriteAttributeString("r", Column(c) + (r + 1).ToString(CultureInfo.InvariantCulture));
                    if (value is decimal number)
                        writer.WriteElementString("v", Ns, number.ToString(CultureInfo.InvariantCulture));
                    else
                    {
                        writer.WriteAttributeString("t", "inlineStr");
                        writer.WriteStartElement("is", Ns);
                        writer.WriteElementString("t", Ns, Convert.ToString(value, CultureInfo.InvariantCulture));
                        writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndDocument();
        }
        return stream.ToArray();
    }

    private static string Column(int index)
    {
        var name = string.Empty;
        for (var value = index + 1; value > 0; value = (value - 1) / 26) name = (char)('A' + (value - 1) % 26) + name;
        return name;
    }

    private static void AddEntry(ZipArchive archive, string name, string xml)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name, CompressionLevel.Optimal).Open(), new System.Text.UTF8Encoding(false));
        writer.Write(xml);
    }
}
