using Blend.DataService.BlendCreation;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Blend.BlazorApp.Services;

public sealed class StoresInstructionPdfService(IHostEnvironment environment)
{
    public byte[] Generate(string companyName, string blendNo, IReadOnlyList<StoresInstructionRecord> instructions)
    {
        if (!environment.IsDevelopment()) throw new InvalidOperationException("PDF reports are available only in Development under the QuestPDF evaluation license.");
        ArgumentException.ThrowIfNullOrWhiteSpace(blendNo);
        ArgumentNullException.ThrowIfNull(instructions);
        if (instructions.Count == 0) throw new InvalidOperationException("Add an instruction before printing.");
        QuestPDF.Settings.License = LicenseType.Evaluation;
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(32);
            page.DefaultTextStyle(style => style.FontSize(10));
            page.Header().PaddingBottom(18).Column(column =>
            {
                column.Item().Text(companyName).FontSize(15).Bold();
                column.Item().PaddingTop(8).Text("Stores Instructions").FontSize(13).Bold();
                column.Item().PaddingTop(5).Text("Blend no: " + blendNo);
            });
            page.Content().Column(column =>
            {
                column.Spacing(8);
                foreach (var instruction in instructions)
                    column.Item().Text(instruction.Instruction);
            });
            page.Footer().AlignRight().Text(text => { text.CurrentPageNumber(); text.Span(" / "); text.TotalPages(); });
        })).GeneratePdf();
    }
}
