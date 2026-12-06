using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Blend.BlazorApp.Services;
using Blend.BusinessService.BlendCreation;
using Blend.DataService.BlendCreation;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class BlendExportDownloadServiceTests
{
    [TestMethod]
    public void GeneratesLegacyExcelWorkbookAndBothTabDelimitedFiles()
    {
        var blends = new FakeBlends
        {
            StraightLines = [new() { SaleDate = "04/12/2026", SaleCode = "5", BrokerCode = "BR", LotNo = "LOT-1", Invoice = "INV-1", GardenMark = "GM", Grade = "G1", Rate = "12.50", Qty = "10", Value = "125.00" }],
            Balances = [new() { ClosedDate = "03/12/2026", BlendNo = "B-10", BB = "2.5", BG = "0.5", ClosedRate = "11.25" }]
        };
        var service = new BlendExportDownloadService(blends);

        var excel = service.Generate(17, "B/12", BlendDownloadKind.Excel);
        Assert.AreEqual("B-12.xlsx", excel.FileName);
        Assert.AreEqual("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.ContentType);
        using (var archive = new ZipArchive(new MemoryStream(excel.Content), ZipArchiveMode.Read))
        {
            var workbook = XDocument.Load(archive.GetEntry("xl/workbook.xml")!.Open());
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            CollectionAssert.AreEqual(new[] { "SL", "BL" }, workbook.Descendants(ns + "sheet").Select(sheet => sheet.Attribute("name")!.Value).ToArray());
            var straightLines = XDocument.Load(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            StringAssert.Contains(straightLines.ToString(), "Date of sale");
            StringAssert.Contains(straightLines.ToString(), "125");
            var balances = XDocument.Load(archive.GetEntry("xl/worksheets/sheet2.xml")!.Open());
            StringAssert.Contains(balances.ToString(), "Blend Balance");
            StringAssert.Contains(balances.ToString(), "B-10");
        }

        var straightText = service.Generate(17, "B/12", BlendDownloadKind.StraightLinesText);
        Assert.AreEqual("B-12-SL.txt", straightText.FileName);
        var sl = Encoding.UTF8.GetString(straightText.Content);
        StringAssert.Contains(sl, "Date of sale\tSale Code\tBr Code");
        StringAssert.Contains(sl, "04/12/2026\t5\tBR\tLOT-1\tINV-1");

        var balanceText = service.Generate(17, "B/12", BlendDownloadKind.BlendBalancesText);
        Assert.AreEqual("B-12-BL.txt", balanceText.FileName);
        var bl = Encoding.UTF8.GetString(balanceText.Content);
        StringAssert.Contains(bl, "Date of Blend\tBlend No\tBlend Balance\tBlend Gain\tBlend Avg per KG");
        StringAssert.Contains(bl, "03/12/2026\tB-10\t2.5\t0.5\t11.25");
        Assert.AreEqual(2, blends.StraightLineCalls);
        Assert.AreEqual(2, blends.BalanceCalls);
    }

    [TestMethod]
    public void RejectsInvalidBlendAndFileKind()
    {
        var service = new BlendExportDownloadService(new FakeBlends());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.Generate(0, "B-1", BlendDownloadKind.Excel));
        Assert.ThrowsExactly<ArgumentException>(() => service.Generate(1, " ", BlendDownloadKind.Excel));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.Generate(1, "B-1", (BlendDownloadKind)99));
    }

    private sealed class FakeBlends : IBlendCreationService
    {
        public IReadOnlyList<BlendExportStraightLineRecord> StraightLines { get; set; } = [];
        public IReadOnlyList<BlendExportBalanceRecord> Balances { get; set; } = [];
        public int StraightLineCalls { get; private set; }
        public int BalanceCalls { get; private set; }
        public IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long id) { StraightLineCalls++; return StraightLines; }
        public IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long id) { BalanceCalls++; return Balances; }
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => throw new NotSupportedException();
        public IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId) => throw new NotSupportedException();
        public BlendDetails GetBlendById(long id) => throw new NotSupportedException();
        public BlendHeaderRecord? GetBlendInfoById(long id) => throw new NotSupportedException();
        public BlendTraceSummary GetBlendTraceSummary(long id) => throw new NotSupportedException();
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
}
