using System.Globalization;
using System.Text.RegularExpressions;
using Blend.BlazorApp.Authentication;
using Blend.BusinessService.Reports.Purchase;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Blend.BlazorApp.Services;

public sealed class CanisterSheetPdfService(IHostEnvironment environment)
{
    public byte[] Generate(string? companyName, IReadOnlyList<CanisterSheet> rows, string printedBy, DateTimeOffset printedAt, string dateFormat)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("The QuestPDF evaluation report is available only in Development.");
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) throw new ArgumentException("The canister sheet contains no data.", nameof(rows));
        ArgumentException.ThrowIfNullOrWhiteSpace(printedBy);
        if (!CompanyDateFormats.IsSupported(dateFormat)) throw new ArgumentOutOfRangeException(nameof(dateFormat));

        QuestPDF.Settings.License = LicenseType.Evaluation;
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontSize(9));
            page.Header().PaddingBottom(12).Column(header =>
            {
                header.Item().Text("Canister Sheet - " + (companyName ?? string.Empty)).Bold().FontSize(15);
                header.Item().Text("Sale date: " + CompanyDateFormats.Format(rows[0].SaleDate, dateFormat));
            });
            page.Content().Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.RelativeColumn(); columns.RelativeColumn(); });
                foreach (var row in rows)
                    table.Cell().Padding(4).ShowEntire().Border(1).BorderColor(Colors.Grey.Darken1).Column(card =>
                    {
                        card.Item().Background(Colors.Grey.Lighten2).Padding(8).Row(header =>
                        {
                            header.RelativeItem().Text($"{row.BoxNo}   {row.Grade}").Bold();
                            header.RelativeItem().AlignRight().Text($"{CompanyDateFormats.Format(row.SaleDate, dateFormat)}   {row.SaleType}").Bold();
                        });
                        card.Item().Padding(8).Row(details =>
                        {
                            details.RelativeItem().PaddingRight(4).Column(left =>
                            {
                                AddField(left, "Broker", row.BrokerName);
                                AddField(left, "Garden Mark", row.GardenMark);
                                AddField(left, "Grade", row.Grade);
                                AddField(left, "Packing", FormatLineQuantity(row.LineQty));
                                AddField(left, "Tin No", row.TinNo);
                                AddField(left, "Standard", row.Standard);
                                AddField(left, "Repeated Line Qty", FormatLineQuantity(row.RepeatedLineQty));
                            });
                            details.RelativeItem().PaddingLeft(4).Column(right =>
                            {
                                AddField(right, "Lot", row.LotNo);
                                AddField(right, "Invoice", row.Invoice);
                                AddField(right, "Price", FormatNumber(row.Rate));
                                AddField(right, "Qty", FormatNumber(row.Qty));
                            });
                        });
                    });
            });
            page.Footer().PaddingTop(8).Row(footer =>
            {
                footer.RelativeItem().Text($"Printed by: {printedBy} | Printed at: {printedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC");
                footer.ConstantItem(60).AlignRight().Text(text => { text.Span("Page "); text.CurrentPageNumber(); });
            });
        })).GeneratePdf();
    }

    private static void AddField(ColumnDescriptor box, string label, string? value) =>
        box.Item().PaddingVertical(1).Text(text =>
        {
            text.Span(label + ": ").Bold();
            text.Span(value ?? string.Empty);
        });

    private static string FormatLineQuantity(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var parts = value.Split("CS", StringSplitOptions.None);
        if (parts.Length == 1) return FormatNumber(parts[0]);
        if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
            throw new ArgumentException("The canister sheet contains an invalid line quantity.");
        return FormatNumber(parts[0]) + "CS" + FormatNumber(parts[1]);
    }

    private static string FormatNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var number = value.Trim();
        if (!Regex.IsMatch(number, @"^[+-]?(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)(?:\.[0-9]+)?$"))
            throw new ArgumentException("The canister sheet contains an invalid numeric value.");
        var parts = number.Replace(",", "").Split('.');
        var integer = Regex.Replace(parts[0], @"(?<=\d)(?=(?:\d{3})+$)", ",");
        return parts.Length == 2 ? integer + "." + parts[1] : integer;
    }
}
