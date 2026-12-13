using Blend.BusinessService.TeaCollection;
using Blend.DataService.TeaCollection;

namespace Blend.BusinessService.Tests.TeaCollection;

[TestClass]
public sealed class TeaCollectionServiceTests
{
    [TestMethod]
    public void SearchesNormalizeLegacyTokens()
    {
        var data = new FakeData();
        var service = new TeaCollectionService(data);
        service.GetCollectionNotes("all");
        Assert.AreEqual("", data.Search);
        service.GetStraightLines("A~1", "all", " 7 ");
        Assert.AreEqual(("A/1", "", "7"), data.Lines);
        Assert.ThrowsExactly<ArgumentNullException>(() => service.GetStraightLines(null!, "", ""));
    }

    [TestMethod]
    public void PrintParsesCnPrefixAndRejectsBadNumbers()
    {
        var data = new FakeData();
        var service = new TeaCollectionService(data);
        service.GetCollectionNotePrint("CN12");
        Assert.AreEqual(12, data.PrintId);
        data.PrintId = 0;
        Assert.AreEqual(0, service.GetCollectionNotePrint("CNx").Count);
        Assert.AreEqual(0, data.PrintId);
    }

    [TestMethod]
    public void CreateRequiresUser()
    {
        var data = new FakeData();
        var service = new TeaCollectionService(data);
        Assert.IsFalse(service.CreateCollectionNote(" ").Succeeded);
        Assert.IsTrue(service.CreateCollectionNote(" op ").Succeeded);
        Assert.AreEqual("op", data.CreatedBy);
    }

    [TestMethod]
    public void MarkReceivedValidatesAndMaps()
    {
        var data = new FakeData();
        var service = new TeaCollectionService(data);
        var date = new DateTime(2026, 12, 1);
        Assert.IsFalse(service.MarkReceived(new MarkCollectionRequest("CN5", 3, true, null, "u")).Succeeded);
        Assert.IsFalse(service.MarkReceived(new MarkCollectionRequest("zz", 3, true, date, "u")).Succeeded);
        Assert.IsFalse(service.MarkReceived(new MarkCollectionRequest("CN5", 0, true, date, "u")).Succeeded);
        Assert.IsNull(data.Item);
        Assert.IsTrue(service.MarkReceived(new MarkCollectionRequest("CN5", 3, true, date, "u")).Succeeded);
        Assert.AreEqual(5, data.Item!.CollectionNoteId);
        Assert.AreEqual(date, data.Item.CollectionDate);
        Assert.IsTrue(service.MarkReceived(new MarkCollectionRequest("CN5", 3, false, date, "u")).Succeeded);
        Assert.IsNull(data.Item!.CollectionDate);
    }

    [TestMethod]
    public void StoreLocationValidatesAndNoRowBecomesFailure()
    {
        var data = new FakeData();
        var service = new TeaCollectionService(data);
        Assert.IsFalse(service.SetStoreLocation(1, " ", "u").Succeeded);
        Assert.IsFalse(service.SetStoreLocation(1, "12345678901", "u").Succeeded);
        Assert.IsTrue(service.SetStoreLocation(1, " A1 ", "u").Succeeded);
        Assert.AreEqual("A1", data.Item!.StoreLocation);
        data.Error = new InvalidOperationException("The collection update did not report an affected row.");
        Assert.IsFalse(service.SetStoreLocation(1, "A1", "u").Succeeded);
    }

    private sealed class FakeData : ITeaCollectionDataService
    {
        public string? Search;
        public (string, string, string)? Lines;
        public int PrintId;
        public string? CreatedBy;
        public CollectionNoteItemRecord? Item;
        public Exception? Error;

        public IReadOnlyList<CollectionNoteRecord> GetCollectionNotes(string search) { Search = search; return []; }
        public CollectionNoteRecord? GetLatestCollectionNote() => null;
        public IReadOnlyList<CollectionLineRecord> GetStraightLines(string boxNo, string lotNo, string invoice) { Lines = (boxNo, lotNo, invoice); return []; }
        public IReadOnlyList<CollectionReportRecord> GetCollectionNotePrint(int noteId) { PrintId = noteId; return []; }
        public void CreateCollectionNote(string user) => CreatedBy = user;
        public void MarkCollectionNoteItem(CollectionNoteItemRecord item) { if (Error is not null) throw Error; Item = item; }
        public void MarkStoreLocation(CollectionNoteItemRecord item) { if (Error is not null) throw Error; Item = item; }
    }
}
