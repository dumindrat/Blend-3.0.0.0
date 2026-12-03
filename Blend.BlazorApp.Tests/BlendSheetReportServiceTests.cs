using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Services;
using Blend.BusinessService.BlendCreation;
using Blend.BusinessService.Reports.Blend;
using Blend.DataService.BlendCreation;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class BlendSheetReportServiceTests
{
    [TestMethod]
    public void GeneratesBlendSheetPdfForOwnedBlend()
    {
        var reports = new FakeReports();
        var service = Create(reports, Environments.Development);
        using var document = PdfDocument.Open(service.Generate(5, BlendReportKind.BlendSheet, "Test Company", 2, "report-user", CompanyDateFormats.DayFirst));
        var text = string.Join("\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
        Assert.AreEqual(5, reports.BlendId);
        foreach (var expected in new[] { "Test Company", "B-100", "Contract A", "Printed by: report-user", "LOT1", "1,250.00" })
            StringAssert.Contains(text, expected);
    }

    [TestMethod]
    public void GeneratesCanisterPdf()
    {
        var service = Create(new FakeReports(), Environments.Development);
        using var document = PdfDocument.Open(service.Generate(5, BlendReportKind.Canister, "Test Company", 2, "user", CompanyDateFormats.MonthFirst));
        var text = string.Join("\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
        StringAssert.Contains(text, "Blend Canister Sheet");
        StringAssert.Contains(text, "STD-1");
    }

    [TestMethod]
    public void OmitsRateAndValueWhenWithoutValues()
    {
        var service = Create(new FakeReports(), Environments.Development);
        using var document = PdfDocument.Open(service.Generate(5, BlendReportKind.BlendSheet, "Test Company", 2, "user", CompanyDateFormats.MonthFirst, new BlendReportOptions(false)));
        var text = string.Join("\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
        StringAssert.Contains(text, "LOT1");
        Assert.IsFalse(text.Contains("Total line value", StringComparison.Ordinal));
        Assert.IsFalse(text.Contains("Average price", StringComparison.Ordinal));
    }

    [TestMethod]
    public void DownloadsExcelEvenInProduction()
    {
        var service = Create(new FakeReports(), Environments.Production);
        var bytes = service.Generate(5, BlendReportKind.BlendSheet, "Test Company", 2, "user", CompanyDateFormats.MonthFirst, new BlendReportOptions(true, true));
        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(bytes));
        using var sheet = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = sheet.ReadToEnd();
        StringAssert.Contains(xml, "B-100");
        StringAssert.Contains(xml, "LOT1");
        Assert.ThrowsExactly<ArgumentException>(() => service.Generate(5, BlendReportKind.Canister, "Test Company", 2, "user", CompanyDateFormats.MonthFirst, new BlendReportOptions(true, true)));
    }

    [TestMethod]
    public void ClosedBlendUsesStoredBalanceAndCanisterRate()
    {
        var header = new BlendSheetParam { IsClosed = true, BB = 7m, BG = 2m, BL = 1m, ExportQty = 1000m };
        var rows = new[] { new BlendSheet { ItemType = 1, Qty = 10m, Value = 100m } };
        var closed = BlendSheetSummary.Create(header, rows, 12.5m);
        Assert.AreEqual((7m, 12.5m, 2m, 1m), (closed.BlendBalance, closed.AveragePrice, closed.Gain, closed.Loss));
        var open = BlendSheetSummary.Create(new BlendSheetParam { ExportQty = 4m, BG = 9m }, rows, 12.5m);
        Assert.AreEqual((6m, 10m, 0m, 0m), (open.BlendBalance, open.AveragePrice, open.Gain, open.Loss));
    }

    [TestMethod]
    public void RejectsBlendFromAnotherCompany()
    {
        var service = Create(new FakeReports(), Environments.Development);
        Assert.ThrowsExactly<BlendNotInCompanyException>(() => service.Generate(99, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst));
    }

    [TestMethod]
    public void RejectsEmptyDataAndProduction()
    {
        Assert.ThrowsExactly<EmptyBlendReportException>(() => Create(new FakeReports { Empty = true }, Environments.Development)
            .Generate(5, BlendReportKind.Canister, "Company", 2, "user", CompanyDateFormats.MonthFirst));
        Assert.ThrowsExactly<InvalidOperationException>(() => Create(new FakeReports(), Environments.Production)
            .Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst));
    }

    private static BlendSheetReportService Create(FakeReports reports, string environmentName)
    {
        var environment = new TestEnvironment(environmentName);
        return new BlendSheetReportService(new FakeBlends(), reports, new BlendReportPdfService(environment), new BlendReportExcelService(), environment);
    }

    private sealed class FakeReports : IBlendReportService
    {
        public int BlendId { get; private set; }
        public bool Empty { get; init; }

        public IReadOnlyList<BlendSheet> GetBlendSheet(int blendId)
        {
            BlendId = blendId;
            return Empty ? [] : [new BlendSheet { ItemType = 1, ItemName = "Line", LotNo = "LOT1", Qty = 1250m, Value = 2500m, SaleDate = "2031-02-14" }];
        }

        public BlendSheetParam? GetBlendSheetParam(int blendId) =>
            new() { BlendNo = "B-100", ContractName = "Contract A", StandardName = "STD-1", DateOfCompletion = "2031-03-01", ExportQty = 1000m };

        public IReadOnlyList<BlendCanister> GetBlendCanister(int blendId) =>
            Empty ? [] : [new BlendCanister { BlendNo = "B-100", Standard = "STD-1", StockType = "Line", StockQty = "10", Rate = "5" }];
    }

    private sealed class FakeBlends : IBlendCreationService
    {
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => [new BlendRecord { Id = 5, BlendNo = "B-100" }];
        public IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId) => throw new NotSupportedException();
        public BlendDetails GetBlendById(long id) => throw new NotSupportedException();
        public BlendHeaderRecord? GetBlendInfoById(long id) => throw new NotSupportedException();
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsById(long id, string itemType) => throw new NotSupportedException();
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsByBoxNo(string boxNo) => throw new NotSupportedException();
        public IReadOnlyList<StraightLineStockRecord> GetStraightLineStock(string search, int companyId, string? searchBy) => throw new NotSupportedException();
        public StraightLineStockGroup? GetStraightLineStockByBoxNo(string boxNo) => throw new NotSupportedException();
        public IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId) => throw new NotSupportedException();
        public IReadOnlyList<BlendQuickSearchRecord> GetBlendQuickSearchItems() => throw new NotSupportedException();
        public string CreateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void UpdateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void DeleteBlend(long blendId) => throw new NotSupportedException();
        public void AddItem(BlendItemRecord item) => throw new NotSupportedException();
        public void RemoveItem(BlendItemRecord item) => throw new NotSupportedException();
        public void EnableTeaBoard(long blendId, string user) => throw new NotSupportedException();
        public void DisableTeaBoard(long blendId, string user) => throw new NotSupportedException();
    }

    private sealed class TestEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
