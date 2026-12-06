using Blend.BusinessService.BlendCreation;
using Blend.DataService.BlendCreation;
using Blend.DataService.Documents;

namespace Blend.BusinessService.Tests.BlendCreation;

[TestClass]
public sealed class BlendCreationServiceTests
{
    [TestMethod]
    public void SearchesNormalizeLegacyValuesAndValidateCompany()
    {
        var data = new FakeData { Blends = [new BlendRecord { Id = 1 }] };
        var service = new BlendCreationService(data);
        var blends = service.GetBlendList("all", 2);
        Assert.AreEqual("", data.Search);
        Assert.AreEqual(2, blends[0].CompanyId);
        service.GetStraightLineStock("12~34", 2, "LotNo");
        Assert.AreEqual("12/34", data.Search);
        Assert.AreEqual("LotNo", data.SearchBy);
        service.GetStraightLineStock("all", 2, null);
        Assert.AreEqual("", data.SearchBy);
        Assert.AreEqual("", data.Search);
        service.GetBlendStock("all", 2);
        Assert.AreEqual("", data.Search);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetBlendList("all", 0));
    }

    [TestMethod]
    public void DetailTotalsAndZeroQuantityAreCalculated()
    {
        var data = new FakeData { Details = [new() { Qty = 2, Value = 10 }, new() { Qty = 4, Value = 11 }] };
        var service = new BlendCreationService(data);
        var result = service.GetBlendById(1);
        Assert.AreEqual(6m, result.Quantity);
        Assert.AreEqual(3.50m, result.AverageRate);
        Assert.HasCount(2, result.Items);
        data.Details = [new() { Qty = 0, Value = 8 }];
        Assert.AreEqual(0m, service.GetBlendById(1).AverageRate);
    }

    [TestMethod]
    public void TraceSummaryMatchesLegacyGroupingAndReadsBothAllocationTypes()
    {
        var info = new BlendCloseSummaryRecord { STDBB = 7 };
        var data = new FakeData
        {
            CloseInfo = info,
            Details = [
                new() { ItemType = "L", SaleType = "MS", BoxNo = "MS1", Qty = 2, Value = 10 },
                new() { ItemType = "L", SaleType = "OL", BoxNo = "OL1", Qty = 3, Value = 12 },
                new() { ItemType = "L", SaleType = "PS", BoxNo = "PS1", Qty = 4, Value = 20 },
                new() { ItemType = "BB", SaleType = "MS", BoxNo = "BB1", Qty = 5, Value = 30 },
                new() { ItemType = "BB", SaleType = "OL", BoxNo = "BB2", Qty = 6, Value = 40 }
            ],
            Allocations = [new() { BlendNo = "DEST", Qty = 8 }]
        };
        var service = new BlendCreationService(data);
        var summary = service.GetBlendTraceSummary(1);
        Assert.AreSame(info, summary.CloseInfo);
        CollectionAssert.AreEqual(new[] { "MS-OL", "PS", "BL" }, summary.Groups.Select(group => group.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "MS1", "OL1", "BB1" }, summary.Groups[0].Items.Select(item => item.BoxNo).ToArray());
        Assert.AreEqual((10m, 52m), (summary.Groups[0].Quantity, summary.Groups[0].Value));
        Assert.AreEqual((4m, 20m), (summary.Groups[1].Quantity, summary.Groups[1].Value));
        Assert.AreEqual((11m, 70m), (summary.Groups[2].Quantity, summary.Groups[2].Value));
        CollectionAssert.AreEqual(new[] { "BB", "STDBG" }, data.AllocationTypes);
        Assert.HasCount(2, summary.Allocations);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetBlendTraceSummary(0));
    }

    [TestMethod]
    public void ExportReadsValidateBlendIdAndReturnStoredProcedureRows()
    {
        var lines = new[] { new BlendExportStraightLineRecord { SaleCode = "5" } };
        var balances = new[] { new BlendExportBalanceRecord { BlendNo = "B-1" } };
        var data = new FakeData { ExportStraightLines = lines, ExportBalances = balances };
        var service = new BlendCreationService(data);
        Assert.AreSame(lines, service.GetBlendExportStraightLines(1));
        Assert.AreSame(balances, service.GetBlendExportBalances(1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetBlendExportStraightLines(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetBlendExportBalances(0));
    }

    [TestMethod]
    public void BoxLookupPreservesEachStockLineAndRejectsDuplicateRows()
    {
        var first = new StraightLineStockRecord { Id = 1, Qty = 2, RowVersion = [1] };
        var repeated = new StraightLineStockRecord { Id = 2, Qty = 3, IsRepeated = true, RowVersion = [2] };
        var data = new FakeData { Stock = [repeated, first] };
        var service = new BlendCreationService(data);
        var group = service.GetStraightLineStockByBoxNo("BOX")!;
        Assert.AreSame(first, group.First);
        Assert.AreSame(repeated, group.Repeated);
        data.Stock = [];
        Assert.IsNull(service.GetStraightLineStockByBoxNo("BOX"));
        data.Stock = [first, first];
        Assert.ThrowsExactly<InvalidOperationException>(() => service.GetStraightLineStockByBoxNo("BOX"));
    }

    [TestMethod]
    public void CreationFormatsDocumentAndValidatesInput()
    {
        var data = new FakeData();
        var service = new BlendCreationService(data);
        var blend = new BlendRecord { CompanyId = 2, Contract = 3, Standard = 4, User = "user", DateOfCompletion = "2026-01-01", IsAutoDocNo = true };
        Assert.AreEqual("0042B", service.CreateBlend(blend));
        blend.ExportQty = -1;
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.CreateBlend(blend));
        var failure = new InvalidOperationException("database error");
        data.Failure = failure;
        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidOperationException>(() => service.GetBlendById(1)));
    }

    private sealed class FakeData : IBlendCreationDataService
    {
        public string? Search { get; set; }
        public string? SearchBy { get; set; }
        public IReadOnlyList<BlendRecord> Blends { get; set; } = [];
        public IReadOnlyList<BlendDetailRecord> Details { get; set; } = [];
        public IReadOnlyList<StraightLineStockRecord> Stock { get; set; } = [];
        public BlendCloseSummaryRecord? CloseInfo { get; set; }
        public IReadOnlyList<BlendAllocationRecord> Allocations { get; set; } = [];
        public IReadOnlyList<BlendExportStraightLineRecord> ExportStraightLines { get; set; } = [];
        public IReadOnlyList<BlendExportBalanceRecord> ExportBalances { get; set; } = [];
        public List<string> AllocationTypes { get; } = [];
        public Exception? Failure { get; set; }
        public IReadOnlyList<BlendRecord> GetBlends(string search, int companyId) { Search = search; return Blends; }
        public IReadOnlyList<BlendRecord> GetBlendsByContractAndStandard(int contractId, int standardId) => [];
        public IReadOnlyList<BlendDetailRecord> GetBlendDetails(long blendId) { if (Failure != null) throw Failure; return Details; }
        public BlendHeaderRecord? GetBlendInfo(long blendId) => null;
        public BlendCloseSummaryRecord? GetBlendCloseSummary(long blendId) => CloseInfo;
        public IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long blendId) => ExportStraightLines;
        public IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long blendId) => ExportBalances;
        public IReadOnlyList<BlendAllocationRecord> GetAllocations(long blendId, string itemType) { AllocationTypes.Add(itemType); return Allocations; }
        public IReadOnlyList<BlendAllocationRecord> GetAllocationsByBoxNo(string boxNo) => [];
        public IReadOnlyList<StraightLineStockRecord> SearchStraightLineStock(string search, int companyId, string searchBy) { Search = search; SearchBy = searchBy; return []; }
        public IReadOnlyList<StraightLineStockRecord> GetStraightLineStockByBoxNo(string boxNo) => Stock;
        public IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId) { Search = search; return []; }
        public IReadOnlyList<BlendQuickSearchRecord> GetQuickSearchItems() => [];
        public string CreateBlend(BlendRecord blend, Func<DocumentRecord, string> formatDocumentNumber) => formatDocumentNumber(new DocumentRecord { DocNo = 42, DocFormat = "0000", Prefix = "B" });
        public void UpdateBlend(BlendRecord blend) { }
        public void DeleteBlend(long blendId) { }
        public void AddItem(BlendItemRecord item) { }
        public void RemoveItem(BlendItemRecord item) { }
        public void SetTeaBoard(long blendId, string user, bool enabled) { }
    }
}
