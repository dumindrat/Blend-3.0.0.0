using System.Globalization;
using Blend.BlazorApp.Authentication;
using Blend.BusinessService.Reports.Blend;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Blend.BlazorApp.Services;

public sealed class BlendReportPdfService(IHostEnvironment environment)
{
    private static readonly float[] BlendSheetColumnWidths = [2.3f, 0.8f, 0.7f, 0.9f, 1.8f, 2f, 1f, 0.9f, 0.6f, 0.7f, 1f, 1f, 1.5f];
    private const int SummaryStartColumn = 6;
    private const int QuantityColumn = 10;

    public byte[] GenerateBlendSheet(string? companyName, BlendSheetParam header, IReadOnlyList<BlendSheet> rows, string printedBy, DateTimeOffset printedAt, string dateFormat, bool withValues)
    {
        Validate(printedBy, dateFormat);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) throw new ArgumentException("The blend sheet contains no data.", nameof(rows));

        var lines = rows.Where(row => row.ItemType == 1).ToArray();
        var balances = rows.Where(row => row.ItemType == 2).ToArray();
        var otherItems = rows.Where(row => row.ItemType is not (1 or 2)).ToArray();
        var summary = LegacyBlendSheetPdfSummary.Create(header, rows);

        QuestPDF.Settings.License = LicenseType.Evaluation;
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontSize(8));
            page.Header().PaddingBottom(10).Column(column =>
            {
                column.Item().Text("Blend Sheet - " + (companyName ?? string.Empty)).Bold().FontSize(15);
                column.Item().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Column(left =>
                    {
                        AddField(left, "Blend no", header.BlendNo);
                        AddField(left, "Contract", header.ContractName);
                        AddField(left, "Standard", header.StandardName);
                    });
                    row.RelativeItem().Column(middle =>
                    {
                        AddField(middle, "Completion", CompanyDateFormats.Format(header.DateOfCompletion, dateFormat));
                        AddField(middle, "Export qty", header.ExportQty?.ToString(CultureInfo.InvariantCulture));
                        if (withValues) AddField(middle, "Average price", summary.AveragePrice?.ToString(CultureInfo.InvariantCulture));
                    });
                    row.RelativeItem().Column(right =>
                    {
                        AddStatusBadge(right, header.IsClosed ? "Closed" : header.TrialVersion);
                    });
                });
            });
            page.Content().Column(column =>
            {
                AddSection(column, "Straight lines", lines, dateFormat, withValues);
                AddSection(column, "Blend balance", balances, dateFormat, withValues, blankBalanceHeadings: true);
                AddSection(column, "Other items", otherItems, dateFormat, withValues);
                AddSummary(column, header, summary, withValues);
                AddExporterDeclaration(column);
            });
            AddFooter(page, printedBy, printedAt);
        })).GeneratePdf();
    }

    public byte[] GenerateBlendCanister(string? companyName, IReadOnlyList<BlendCanister> rows, string printedBy, DateTimeOffset printedAt, string dateFormat)
    {
        Validate(printedBy, dateFormat);
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) throw new ArgumentException("The blend canister sheet contains no data.", nameof(rows));

        QuestPDF.Settings.License = LicenseType.Evaluation;
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontSize(9));
            page.Header().PaddingBottom(10).Column(column =>
            {
                column.Item().Text("Blend Canister Sheet - " + (companyName ?? string.Empty)).Bold().FontSize(15);
                column.Item().Text("Blend no: " + rows[0].BlendNo);
            });
            page.Content().Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.RelativeColumn(2); columns.RelativeColumn(2); columns.RelativeColumn(); columns.RelativeColumn(); });
                table.Header(header => { Head(header, "Standard"); Head(header, "Stock type"); Head(header, "Stock qty"); Head(header, "Rate"); });
                foreach (var row in rows)
                {
                    Cell(table, row.Standard); Cell(table, row.StockType); Cell(table, row.StockQty, true); Cell(table, row.Rate, true);
                }
            });
            AddFooter(page, printedBy, printedAt);
        })).GeneratePdf();
    }

    private void Validate(string printedBy, string dateFormat)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("The QuestPDF evaluation report is available only in Development.");
        ArgumentException.ThrowIfNullOrWhiteSpace(printedBy);
        if (!CompanyDateFormats.IsSupported(dateFormat)) throw new ArgumentOutOfRangeException(nameof(dateFormat));
    }

    private static void AddSection(ColumnDescriptor column, string title, IReadOnlyList<BlendSheet> rows, string dateFormat, bool withValues, bool blankBalanceHeadings = false)
    {
        if (rows.Count == 0) return;
        column.Item().PaddingTop(6).Text(title).Bold().FontSize(10);
        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                var count = withValues ? BlendSheetColumnWidths.Length : QuantityColumn + 1;
                for (var index = 0; index < count; index++) columns.RelativeColumn(BlendSheetColumnWidths[index]);
            });
            table.Header(header =>
            {
                foreach (var (name, index) in (withValues
                                    ? new[] { "Item", "Broker", "Lot", "Invoice", "Sale", "Garden mark", "Grade", "Standard", "Packs", "Net wt", "Qty", "Rate", "Value" }
                                    : new[] { "Item", "Broker", "Lot", "Invoice", "Sale", "Garden mark", "Grade", "Standard", "Packs", "Net wt", "Qty" }).Select((name, index) => (name, index)))
                    Head(header, blankBalanceHeadings && index is >= 1 and <= 7 ? string.Empty : name, name is "Packs" or "Net wt" or "Qty" or "Rate" or "Value");
            });
            foreach (var row in rows)
            {
                var itemDetails = new List<string>();
                if (!string.IsNullOrWhiteSpace(row.ItemName)) itemDetails.Add(row.ItemName);
                if (!string.IsNullOrWhiteSpace(row.TeaCertificates)) itemDetails.Add($"Certificates: {row.TeaCertificates}");
                if (row.ItemType is not (1 or 2)) itemDetails.Add($"Type: {row.ItemType}");
                Cell(table, string.Join("\n", itemDetails)); Cell(table, row.BrokerCode); Cell(table, row.LotNo); Cell(table, row.Invoice);
                Cell(table, $"{row.SaleCode} {CompanyDateFormats.Format(row.SaleDate, dateFormat)} {row.SaleType}".Trim());
                Cell(table, row.GardenMark); Cell(table, row.Grade); Cell(table, row.Standard);

                Cell(table, FormatNumber(row.Packs), true); Cell(table, FormatNumber(row.NetWeight), true);
                Cell(table, FormatNumber(row.Qty), true);
                if (withValues) { Cell(table, FormatNumber(row.Rate), true); Cell(table, FormatNumber(row.Value), true); }
            }
        });
    }

    private static void AddSummary(ColumnDescriptor column, BlendSheetParam header, LegacyBlendSheetPdfSummary summary, bool withValues)
    {
        var beforeSummary = BlendSheetColumnWidths.Take(SummaryStartColumn).Sum();
        var descriptionWidth = BlendSheetColumnWidths.Skip(SummaryStartColumn).Take(QuantityColumn - SummaryStartColumn).Sum();
        var summaryWidth = descriptionWidth + BlendSheetColumnWidths[QuantityColumn] + (withValues ? BlendSheetColumnWidths[11] + BlendSheetColumnWidths[12] : 0);
        column.Item().PaddingTop(8).ShowEntire().Row(row =>
        {
            row.RelativeItem(beforeSummary).AlignRight().PaddingRight(8).Column(packing =>
            {
                AddField(packing, "Packing Avg", FormatNumber(summary.PackingAverage));
                AddField(packing, "Total No of Chest", FormatNumber(summary.TotalPacks));
            });
            row.RelativeItem(summaryWidth).Border(1).BorderColor(Colors.Grey.Darken1).Column(box =>
            {
                box.Item().Padding(4).Text("Summary").Bold().FontSize(10);
                box.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(descriptionWidth);
                        columns.RelativeColumn(BlendSheetColumnWidths[QuantityColumn]);
                        if (withValues) { columns.RelativeColumn(BlendSheetColumnWidths[11]); columns.RelativeColumn(BlendSheetColumnWidths[12]); }
                    });
                    table.Header(head =>
                    {
                        Head(head, "Description");
                        Head(head, "Qty", true);
                        if (withValues) { Head(head, ""); Head(head, "Value", true); }
                    });
                    SummaryRow(table, "Total Line Qty", summary.LineQty, summary.LineValue, withValues);
                    SummaryRow(table, "Blend Balance Used", summary.BalanceQty, summary.BalanceValue, withValues);
                    SummaryRow(table, "Blend Gain Determined", summary.Gain, null, withValues);
                    SummaryRow(table, "Blend Loss", summary.Loss, null, withValues);
                    SummaryRow(table, "Total NetWeight & Values", summary.LineQty + summary.BalanceQty, summary.LineValue + summary.BalanceValue, withValues);
                    SummaryRow(table, "Qty to be Exported", header.ExportQty, null, withValues);
                    SummaryRow(table, "Blend Balance", summary.BlendBalance, null, withValues);
                });
            });
        });
    }

    private static void AddStatusBadge(ColumnDescriptor column, string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return;
        column.Item().PaddingTop(4).AlignLeft().Border(1).BorderColor(Colors.Blue.Darken2)
            .Background(Colors.Blue.Lighten4).CornerRadius(10).PaddingHorizontal(8).PaddingVertical(3)
            .Text(status).Bold().FontColor(Colors.Blue.Darken3);
    }

    private static void AddExporterDeclaration(ColumnDescriptor column)
    {
        column.Item().PaddingTop(12).ShowEntire().Column(declaration =>
        {
            declaration.Item().Text("We hereby declare that the particulars given above are true and correct");
            declaration.Item().PaddingTop(8).Text("Signature of the Exporter :..........................................................................");
        });
    }

    private static void SummaryRow(TableDescriptor table, string label, decimal? quantity, decimal? value, bool withValues)
    {
        Cell(table, label);
        Cell(table, FormatNumber(quantity), true);
        if (withValues) { Cell(table, null); Cell(table, FormatNumber(value), true); }
    }

    private static void Head(TableCellDescriptor header, string text, bool right = false)
    {
        var cell = header.Cell().Background(Colors.Grey.Lighten2).Padding(3);
        (right ? cell.AlignRight() : cell.AlignLeft()).Text(text).Bold();
    }

    private static void Cell(TableDescriptor table, string? text, bool right = false)
    {
        var cell = table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3);
        (right ? cell.AlignRight() : cell).Text(text ?? string.Empty);
    }

    private static void AddField(ColumnDescriptor box, string label, string? value) =>
        box.Item().PaddingVertical(1).Text(text => { text.Span(label + ": ").Bold(); text.Span(value ?? string.Empty); });

    private static void AddFooter(PageDescriptor page, string printedBy, DateTimeOffset printedAt) =>
        page.Footer().PaddingTop(8).Row(footer =>
        {
            footer.RelativeItem().Text($"Printed by: {printedBy} | Printed at: {printedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC");
            footer.ConstantItem(60).AlignRight().Text(text => { text.Span("Page "); text.CurrentPageNumber(); });
        });

    private static string FormatNumber(decimal? value) =>
        value is null ? string.Empty : value.Value.ToString("N2", CultureInfo.InvariantCulture);
}
