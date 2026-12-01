using System.Data;
using Blend.BlazorApp.Authentication;
using Blend.BusinessService.Reports.Purchase;
using Dapper;

namespace Blend.BlazorApp.Services;

public interface ICanisterSheetReportService
{
    byte[] Generate(int saleId, string? companyName, int companyId, string printedBy, string dateFormat);
}

public sealed class EmptyCanisterSheetException() : Exception("No canister sheet data was found for the selected sale.");

public sealed class CanisterSheetReportService(
    IPurchaseReportService purchaseReports,
    CanisterSheetPdfService pdf,
    IHostEnvironment environment,
    Func<IDbConnection> connectionFactory) : ICanisterSheetReportService
{
    public byte[] Generate(int saleId, string? companyName, int companyId, string printedBy, string dateFormat)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("The QuestPDF evaluation report is available only in Development.");
        if (saleId <= 0) throw new ArgumentOutOfRangeException(nameof(saleId));
        if (companyId <= 0) throw new ArgumentOutOfRangeException(nameof(companyId));
        ArgumentException.ThrowIfNullOrWhiteSpace(printedBy);
        if (!CompanyDateFormats.IsSupported(dateFormat)) throw new ArgumentOutOfRangeException(nameof(dateFormat));

        using var connection = connectionFactory();
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        var ownedSale = connection.QuerySingleOrDefault<int?>(
            "SELECT Id FROM purchase_header WITH (HOLDLOCK) WHERE Id = @SaleId AND CompanyId = @CompanyId",
            new { SaleId = saleId, CompanyId = companyId }, transaction);
        if (ownedSale is null) throw new SaleNotInCompanyException();

        var rows = purchaseReports.GetCanisterSheet(saleId);
        if (rows.Count == 0) throw new EmptyCanisterSheetException();
        var document = pdf.Generate(companyName, rows, printedBy, DateTimeOffset.UtcNow, dateFormat);
        transaction.Commit();
        return document;
    }
}
