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
    [DataRow(false)]
    [DataRow(true)]
    public void BlendSheetPdfUsesLegacyGetValuesRegardlessOfClosedStatus(bool isClosed)
    {
        var reports = new FakeReports
        {
            Header = new BlendSheetParam { IsClosed = isClosed, TrialVersion = "Trial", ExportQty = 1000m, ClosedRate = 17.125m, BB = 0m, BG = 2.125m, BL = 1.25m },
            Rows = [
                new BlendSheet { ItemType = 1, Qty = 1250m, Value = 2500m, BrokerCode = "BRX", TinNo = "TIN-X", TeaCertificates = "CERT-X", SaleType = "PRIVATE-X" },
                new BlendSheet { ItemType = 2, Qty = 100m, Value = 300m },
                new BlendSheet { ItemType = 3, ItemName = "OTHER-X", Qty = 5000m, Value = 6000m }
            ]
        };
        using var document = PdfDocument.Open(Create(reports, Environments.Development).Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst));
        var text = string.Join("\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
        foreach (var expected in new[] { "Average price: 17.125", isClosed ? "Closed" : "Trial", "Total Line Qty", "Blend Balance Used", "Blend Gain Determined", "Blend Loss", "Total NetWeight & Values", "Qty to be Exported", "Blend Balance", "1,250.00", "2,500.00", "100.00", "300.00", "1,350.00", "2,800.00", "BRX", "CERT-X", "PRIVATE-X", "OTHER-X" })
            StringAssert.Contains(text, expected);
        foreach (var removedHeader in new[] { "BG:", "BB:", "BL:" })
            Assert.IsFalse(text.Contains(removedHeader, StringComparison.Ordinal));
        Assert.AreEqual(0, reports.CanisterCalls);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BlendSheetPdfUsesCalculatedBalanceWhenStoredBalanceIsMissing(bool isClosed)
    {
        var reports = new FakeReports { Header = new BlendSheetParam { IsClosed = isClosed, ExportQty = 1000m } };
        using var document = PdfDocument.Open(Create(reports, Environments.Development).Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst));
        var text = string.Join("\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
        StringAssert.Contains(text, "Blend Balance 250.00");
        Assert.IsFalse(text.Contains("BB:", StringComparison.Ordinal));
        Assert.IsFalse(text.Contains("Average price: 2", StringComparison.Ordinal));
        Assert.AreEqual(0, reports.CanisterCalls);
    }

    [TestMethod]
    public void BlendBalanceSectionOmitsMetadataHeadersButKeepsItsDataColumns()
    {
        var reports = new FakeReports
        {
            Rows = [
                new BlendSheet { ItemType = 1, ItemName = "LINE", BrokerCode = "BR1", LotNo = "L1", Invoice = "I1", SaleCode = "S1", GardenMark = "G1", Grade = "GR1", Standard = "ST1" },
                new BlendSheet { ItemType = 2, ItemName = "BAL", BrokerCode = "BR2", LotNo = "L2", Invoice = "I2", SaleCode = "S2", GardenMark = "G2", Grade = "GR2", Standard = "ST2" }
            ]
        };
        using var document = PdfDocument.Open(Create(reports, Environments.Development).Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst));
        var words = document.GetPages().SelectMany(page => page.GetWords()).ToArray();
        foreach (var heading in new[] { "Broker", "Lot", "Invoice", "Sale", "Garden", "Grade", "Standard" })
            Assert.AreEqual(1, words.Count(word => word.Text == heading), $"{heading} should be headed only in Straight lines.");
        foreach (var value in new[] { "BR2", "L2", "I2", "S2", "G2", "GR2", "ST2" })
            Assert.IsTrue(words.Any(word => word.Text == value), $"Blend balance data {value} should remain visible.");
    }

    [TestMethod]
    public void LegacyPdfSummaryPreservesMissingFieldsAndTreatsMissingExportAsZero()
    {
        var summary = LegacyBlendSheetPdfSummary.Create(new BlendSheetParam { IsClosed = true },
            [new BlendSheet { ItemType = 1, Qty = 0m }, new BlendSheet { ItemType = 2, Qty = 3m }]);
        Assert.AreEqual(3m, summary.BlendBalance);
        Assert.IsNull(summary.AveragePrice);
        Assert.IsNull(summary.Gain);
        Assert.IsNull(summary.Loss);
    }

    [TestMethod]
    public void ClosedBlendExcelStillUsesCanisterRate()
    {
        var reports = new FakeReports { Header = new BlendSheetParam { IsClosed = true, BB = 7m, ClosedRate = 99m } };
        var bytes = Create(reports, Environments.Production).Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst, new BlendReportOptions(true, true));
        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(bytes));
        using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = reader.ReadToEnd();
        StringAssert.Contains(xml, "<v>5</v>");
        Assert.IsFalse(xml.Contains("<v>99</v>", StringComparison.Ordinal));
        Assert.AreEqual(1, reports.CanisterCalls);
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
    [DataRow(false)]
    [DataRow(true)]
    public void BlendSheetPdfAlignsHeadersAndWidensSaleColumn(bool withValues)
    {
        var reports = new FakeReports
        {
            Rows = [new BlendSheet { ItemType = 1, ItemName = "ITEMX", BrokerCode = "BRX", TinNo = "TINX", LotNo = "LOTX", Invoice = "INVX", SaleCode = "SALEX", GardenMark = "GARDENX", Grade = "GRADEX", Standard = "STDX", Packs = 11.11m, NetWeight = 22.22m, Qty = 33.33m, Rate = 44.44m, Value = 55.55m }]
        };
        using var document = PdfDocument.Open(Create(reports, Environments.Development).Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst, new BlendReportOptions(withValues)));
        var words = document.GetPage(1).GetWords().ToArray();
        foreach (var (header, value) in new[] { ("Item", "ITEMX"), ("Broker", "BRX"), ("Lot", "LOTX"), ("Invoice", "INVX"), ("Sale", "SALEX"), ("Garden", "GARDENX"), ("Grade", "GRADEX"), ("Standard", "STDX") })
        {
            var heading = words.Single(word => word.Text == header);
            var data = words.Single(word => word.Text == value);
            Assert.IsTrue(Math.Abs(heading.BoundingBox.Left - data.BoundingBox.Left) < 1.5, $"{header} should be left-aligned with {value}.");
        }
        var numericColumns = new List<(string Header, string Value)> { ("Packs", "11.11"), ("wt", "22.22"), ("Qty", "33.33") };
        if (withValues) numericColumns.AddRange([("Rate", "44.44"), ("Value", "55.55")]);
        foreach (var (header, value) in numericColumns)
        {
            var heading = words.Where(word => word.Text == header).OrderByDescending(word => word.BoundingBox.Bottom).First();
            var data = words.Where(word => word.Text == value).OrderByDescending(word => word.BoundingBox.Bottom).First();
            Assert.IsTrue(Math.Abs(heading.BoundingBox.Right - data.BoundingBox.Right) < 1.5, $"{header} should be right-aligned with {value}.");
        }
        var item = words.Single(word => word.Text == "Item").BoundingBox.Left;
        var broker = words.Single(word => word.Text == "Broker").BoundingBox.Left;
        var lot = words.Single(word => word.Text == "Lot").BoundingBox.Left;
        var invoice = words.Single(word => word.Text == "Invoice").BoundingBox.Left;
        var sale = words.Single(word => word.Text == "Sale").BoundingBox.Left;
        var garden = words.Single(word => word.Text == "Garden").BoundingBox.Left;
        Assert.IsTrue(broker - item > 2 * (lot - broker), "Item should remain wider than the three-character Broker column.");
        Assert.IsTrue(garden - sale > 2 * (invoice - lot), "Sale should have room for the added characters.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BoxedSummaryShowsRequestedFiguresAtEndOfReport(bool withValues)
    {
        var reports = new FakeReports
        {
            Header = new BlendSheetParam { ExportQty = 12.34m, BB = 3.45m, BG = 2.34m, BL = 1.23m },
            Rows = [
                new BlendSheet { ItemType = 1, Qty = 19.11m, Value = 12345.67m, Packs = 2m, NetWeight = 100m },
                new BlendSheet { ItemType = 2, Qty = 7.22m, Value = 765.43m, Packs = 1m, NetWeight = 20m },
                new BlendSheet { ItemType = 3, ItemName = "LASTITEM", Qty = 999m, Value = 999m, Packs = 50m, NetWeight = 500m }
            ]
        };
        using var document = PdfDocument.Open(Create(reports, Environments.Development).Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst, new BlendReportOptions(withValues)));
        var page = document.GetPage(document.NumberOfPages);
        var words = page.GetWords().ToArray();
        var reportText = string.Join(" ", words.Select(word => word.Text));
        StringAssert.Contains(reportText, "We hereby declare that the particulars given above are true and correct");
        StringAssert.Contains(reportText, "Signature of the Exporter");
        Assert.IsTrue(reportText.IndexOf("correct", StringComparison.Ordinal) < reportText.IndexOf("Signature", StringComparison.Ordinal));
        var summaryHeading = words.Single(word => word.Text == "Summary");
        var packingLabel = words.Single(word => word.Text == "Packing");
        var chestLabel = words.Single(word => word.Text.StartsWith("Chest", StringComparison.Ordinal));
        var lastItem = words.Single(word => word.Text == "LASTITEM");
        Assert.IsTrue(summaryHeading.BoundingBox.Top < lastItem.BoundingBox.Bottom);
        Assert.IsTrue(packingLabel.BoundingBox.Right < summaryHeading.BoundingBox.Left);
        Assert.IsTrue(chestLabel.BoundingBox.Right < summaryHeading.BoundingBox.Left);
        StringAssert.Contains(string.Join(" ", words.Select(word => word.Text)), "40.00");
        StringAssert.Contains(string.Join(" ", words.Select(word => word.Text)), "3.00");
        var lastSummaryRow = words.Where(word => word.Text == "Balance" && word.BoundingBox.Top < summaryHeading.BoundingBox.Bottom).OrderBy(word => word.BoundingBox.Bottom).First();
        var summaryWords = words.Where(word => word.BoundingBox.Top < summaryHeading.BoundingBox.Bottom && word.BoundingBox.Bottom >= lastSummaryRow.BoundingBox.Bottom - 1).ToArray();
        Assert.IsTrue(summaryHeading.BoundingBox.Left > page.Width / 2, "The summary box should be on the right.");
        var detailQty = words.Where(word => word.Text == "Qty" && word.BoundingBox.Bottom > summaryHeading.BoundingBox.Top).OrderByDescending(word => word.BoundingBox.Bottom).First();
        var totalQty = summaryWords.Single(word => word.Text == "26.33");
        Assert.IsTrue(Math.Abs(detailQty.BoundingBox.Right - totalQty.BoundingBox.Right) < 2, "The total quantity should align with the detail quantity column.");
        if (withValues)
        {
            var detailValue = words.Where(word => word.Text == "Value" && word.BoundingBox.Bottom > summaryHeading.BoundingBox.Top).OrderByDescending(word => word.BoundingBox.Bottom).First();
            var totalValue = summaryWords.Single(word => word.Text == "13,111.10");
            Assert.IsTrue(Math.Abs(detailValue.BoundingBox.Right - totalValue.BoundingBox.Right) < 2, "The total value should align with the detail value column.");
        }
        foreach (var (label, quantity, value) in new[]
        {
            ("Line", "19.11", "12,345.67"), ("Used", "7.22", "765.43"),
            ("Determined", "2.34", ""), ("Loss", "1.23", ""),
            ("NetWeight", "26.33", "13,111.10"), ("Exported", "12.34", "")
        })
        {
            var labelWord = words.Single(word => word.Text == label && word.BoundingBox.Top < summaryHeading.BoundingBox.Bottom);
            var rowWords = words.Where(word => Math.Abs(word.BoundingBox.Bottom - labelWord.BoundingBox.Bottom) < 1).ToArray();
            Assert.IsTrue(rowWords.Any(word => word.Text == quantity), $"{label} quantity is missing.");
            if (withValues && value.Length != 0) Assert.IsTrue(rowWords.Any(word => word.Text == value), $"{label} value is missing.");
        }
        var blendBalance = words.Where(word => word.Text == "Balance" && word.BoundingBox.Top < summaryHeading.BoundingBox.Bottom).OrderBy(word => word.BoundingBox.Bottom).First();
        Assert.IsTrue(words.Any(word => word.Text == "3.45" && Math.Abs(word.BoundingBox.Bottom - blendBalance.BoundingBox.Bottom) < 1));
        if (!withValues)
        {
            Assert.IsFalse(words.Any(word => word.Text is "12,345.67" or "765.43" or "13,111.10"));
        }
    }

    [TestMethod]
    public void BlendSheetSummaryAndDeclarationFollowTheLastRowAcrossPages()
    {
        var reports = new FakeReports { Rows = Enumerable.Range(1, 150).Select(i => new BlendSheet { ItemType = 1, ItemName = $"ITEM{i:D3}", Qty = 1 }).ToArray() };
        using var document = PdfDocument.Open(Create(reports, Environments.Development).Generate(5, BlendReportKind.BlendSheet, "Company", 2, "user", CompanyDateFormats.MonthFirst));
        Assert.IsTrue(document.NumberOfPages > 1);
        var pages = document.GetPages().Select(page => string.Join(" ", page.GetWords().Select(word => word.Text))).ToArray();
        Assert.IsTrue(pages.Any(text => text.Contains("Summary", StringComparison.Ordinal)));
        StringAssert.Contains(pages[^1], "We hereby declare that the particulars given above are true and correct");
        StringAssert.Contains(pages[^1], "Signature of the Exporter");
        Assert.IsTrue(string.Join(" ", pages).IndexOf("ITEM150", StringComparison.Ordinal) < string.Join(" ", pages).IndexOf("We hereby declare", StringComparison.Ordinal));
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
        public int CanisterCalls { get; private set; }
        public bool Empty { get; init; }
        public BlendSheetParam? Header { get; init; }
        public IReadOnlyList<BlendSheet>? Rows { get; init; }

        public IReadOnlyList<BlendSheet> GetBlendSheet(int blendId)
        {
            BlendId = blendId;
            return Empty ? [] : Rows ?? [new BlendSheet { ItemType = 1, ItemName = "Line", LotNo = "LOT1", Qty = 1250m, Value = 2500m, SaleDate = "2031-02-14" }];
        }

        public BlendSheetParam? GetBlendSheetParam(int blendId) =>
            Header ?? new() { BlendNo = "B-100", ContractName = "Contract A", StandardName = "STD-1", DateOfCompletion = "2031-03-01", ExportQty = 1000m };

        public IReadOnlyList<BlendCanister> GetBlendCanister(int blendId)
        {
            CanisterCalls++;
            return Empty ? [] : [new BlendCanister { BlendNo = "B-100", Standard = "STD-1", StockType = "Line", StockQty = "10", Rate = "5" }];
        }
    }

    private sealed class FakeBlends : IBlendCreationService
    {
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => [new BlendRecord { Id = 5, BlendNo = "B-100" }];
        public IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId) => throw new NotSupportedException();
        public BlendDetails GetBlendById(long id) => throw new NotSupportedException();
        public BlendHeaderRecord? GetBlendInfoById(long id) => throw new NotSupportedException();
        public BlendTraceSummary GetBlendTraceSummary(long id) => throw new NotSupportedException();
        public IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long id) => throw new NotSupportedException();
        public IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long id) => throw new NotSupportedException();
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
