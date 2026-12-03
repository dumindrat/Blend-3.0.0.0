using Blend.BlazorApp.Authentication;
using Blend.BusinessService.BlendCreation;
using Blend.BusinessService.Reports.Blend;

namespace Blend.BlazorApp.Services;

public enum BlendReportKind { BlendSheet, Canister }

public sealed record BlendReportOptions(bool WithValues = true, bool Excel = false);

public interface IBlendSheetReportService
{
    byte[] Generate(int blendId, BlendReportKind kind, string? companyName, int companyId, string printedBy, string dateFormat, BlendReportOptions? options = null);
}

public sealed class BlendNotInCompanyException() : Exception("The selected blend is not available for the working company.");
public sealed class EmptyBlendReportException() : Exception("No report data was found for the selected blend.");

public sealed class BlendSheetReportService(
    IBlendCreationService blends,
    IBlendReportService reports,
    BlendReportPdfService pdf,
    BlendReportExcelService excel,
    IHostEnvironment environment) : IBlendSheetReportService
{
    public byte[] Generate(int blendId, BlendReportKind kind, string? companyName, int companyId, string printedBy, string dateFormat, BlendReportOptions? options = null)
    {
        options ??= new();
        if (!options.Excel && !environment.IsDevelopment())
            throw new InvalidOperationException("The QuestPDF evaluation report is available only in Development.");
        if (blendId <= 0) throw new ArgumentOutOfRangeException(nameof(blendId));
        if (companyId <= 0) throw new ArgumentOutOfRangeException(nameof(companyId));
        ArgumentException.ThrowIfNullOrWhiteSpace(printedBy);
        if (!CompanyDateFormats.IsSupported(dateFormat)) throw new ArgumentOutOfRangeException(nameof(dateFormat));
        if (options.Excel && kind != BlendReportKind.BlendSheet) throw new ArgumentException("Only the blend sheet can be downloaded.", nameof(options));

        if (!blends.GetBlendList("all", companyId).Any(blend => blend.Id == blendId)) throw new BlendNotInCompanyException();

        if (kind == BlendReportKind.Canister)
        {
            var canisters = reports.GetBlendCanister(blendId);
            if (canisters.Count == 0) throw new EmptyBlendReportException();
            return pdf.GenerateBlendCanister(companyName, canisters, printedBy, DateTimeOffset.UtcNow, dateFormat);
        }

        var rows = reports.GetBlendSheet(blendId);
        var header = reports.GetBlendSheetParam(blendId);
        if (rows.Count == 0 || header is null) throw new EmptyBlendReportException();
        decimal? closedRate = null;
        if (header.IsClosed && decimal.TryParse(reports.GetBlendCanister(blendId).FirstOrDefault()?.Rate, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var rate))
            closedRate = rate;
        return options.Excel
            ? excel.GenerateBlendSheet(companyName, header, rows, closedRate, printedBy, DateTimeOffset.UtcNow, dateFormat, options.WithValues)
            : pdf.GenerateBlendSheet(companyName, header, rows, closedRate, printedBy, DateTimeOffset.UtcNow, dateFormat, options.WithValues);
    }
}