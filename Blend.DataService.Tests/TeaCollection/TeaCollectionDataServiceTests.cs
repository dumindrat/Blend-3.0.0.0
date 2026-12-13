using System.Reflection;
using Blend.DataService.Mapping;
using Blend.DataService.TeaCollection;

namespace Blend.DataService.Tests.TeaCollection;

[TestClass]
public sealed class TeaCollectionDataServiceTests
{
    [TestMethod]
    public void ReadsUseActualProcedureSignaturesAndNormalizeLegacyAll()
    {
        var mapper = new RecordingMapper();
        var service = new TeaCollectionDataService(mapper);
        service.GetCollectionNotes("all");
        Check(mapper, "query", "trn_CollectionNoteGet", ("Id", ""));
        service.GetCollectionNotes("123");
        Check(mapper, "query", "trn_CollectionNoteGet", ("Id", "123"));
        Assert.IsNull(service.GetLatestCollectionNote());
        Check(mapper, "single", "trn_CollectionNoteMaxGet");
        service.GetStraightLines("all", "LOT", "INV");
        Check(mapper, "query", "trn_CollectionNoteItemsGet", ("searchStr", ""), ("LotNo", "LOT"), ("InvNo", "INV"));
        service.GetStraightLines("BOX", "all", "all");
        Check(mapper, "query", "trn_CollectionNoteItemsGet", ("searchStr", "BOX"), ("LotNo", ""), ("InvNo", ""));
        service.GetCollectionNotePrint(42);
        Check(mapper, "query", "rpt_CollectionNote", ("No", 42));
    }

    [TestMethod]
    public void WritesPassAllExpectedValues()
    {
        var mapper = new RecordingMapper();
        var service = new TeaCollectionDataService(mapper);
        var date = new DateTime(2026, 12, 13);
        var item = new CollectionNoteItemRecord { StockReceived = true, CollectionNoteId = 12, PurchaseId = 4000000000L, CollectionDate = date, StoreLocation = "A1", User = "operator" };
        service.CreateCollectionNote("operator");
        Check(mapper, "execute", "trn_CollectionNoteInsert", ("User", "operator"));
        service.MarkCollectionNoteItem(item);
        Check(mapper, "execute", "trn_CollectionNoteUpdateLines", ("StockReceived", true), ("CollectionNoteNo", 12), ("PurchaseId", 4000000000L), ("CollectionDate", date), ("User", "operator"));
        service.MarkStoreLocation(item);
        Check(mapper, "execute", "trn_CollectionNoteMarkStoreLocation", ("PurchaseId", 4000000000L), ("StoreLocation", "A1"), ("User", "operator"));
        item.StockReceived = false; item.CollectionNoteId = 0; item.CollectionDate = null;
        service.MarkCollectionNoteItem(item);
        Check(mapper, "execute", "trn_CollectionNoteUpdateLines", ("StockReceived", false), ("CollectionNoteNo", 0), ("PurchaseId", 4000000000L), ("CollectionDate", null), ("User", "operator"));
    }

    [TestMethod]
    public void ValidationAndDatabaseErrorsAreNotHidden()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new TeaCollectionDataService(null!));
        var mapper = new RecordingMapper();
        var service = new TeaCollectionDataService(mapper);
        Assert.ThrowsExactly<ArgumentNullException>(() => service.GetCollectionNotes(null!));
        Assert.ThrowsExactly<ArgumentException>(() => service.GetStraightLines(new string('x', 46), "", ""));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetCollectionNotePrint(0));
        Assert.ThrowsExactly<ArgumentException>(() => service.CreateCollectionNote(" "));
        Assert.ThrowsExactly<ArgumentNullException>(() => service.MarkCollectionNoteItem(null!));
        Assert.ThrowsExactly<ArgumentException>(() => service.MarkCollectionNoteItem(new CollectionNoteItemRecord { PurchaseId = 1, StockReceived = true, User = "user" }));
        Assert.ThrowsExactly<ArgumentException>(() => service.MarkStoreLocation(new CollectionNoteItemRecord { PurchaseId = 1, StoreLocation = new string('x', 11), User = "user" }));
        mapper.Affected = 0;
        Assert.ThrowsExactly<InvalidOperationException>(() => service.MarkCollectionNoteItem(new CollectionNoteItemRecord { PurchaseId = 1, User = "user" }));
        mapper.Affected = -1;
        Assert.ThrowsExactly<InvalidOperationException>(() => service.MarkStoreLocation(new CollectionNoteItemRecord { PurchaseId = 1, StoreLocation = "A", User = "user" }));
        var error = new InvalidOperationException("database error"); mapper.Failure = error;
        Assert.AreSame(error, Assert.ThrowsExactly<InvalidOperationException>(() => service.GetLatestCollectionNote()));
        Assert.AreSame(error, Assert.ThrowsExactly<InvalidOperationException>(() => service.CreateCollectionNote("user")));
    }

    private static void Check(RecordingMapper mapper, string kind, string procedure, params (string Name, object? Value)[] parameters)
    {
        Assert.AreEqual(kind, mapper.Kind);
        Assert.AreEqual(procedure, mapper.Procedure);
        var properties = mapper.Parameters?.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public) ?? [];
        Assert.AreEqual(parameters.Length, properties.Length);
        foreach (var (name, value) in parameters)
            Assert.AreEqual(value, properties.Single(property => property.Name == name).GetValue(mapper.Parameters), name);
    }

    private sealed class RecordingMapper : IStoredProcedureMapper
    {
        public string? Kind { get; private set; }
        public string? Procedure { get; private set; }
        public object? Parameters { get; private set; }
        public Exception? Failure { get; set; }
        public int Affected { get; set; } = 1;
        public T? QuerySingleOrDefault<T>(string procedureName, object? parameters = null) where T : class { Record("single", procedureName, parameters); return null; }
        public IReadOnlyList<T> Query<T>(string procedureName, object? parameters = null) { Record("query", procedureName, parameters); return []; }
        public int Execute(string procedureName, object? parameters = null) { Record("execute", procedureName, parameters); return Affected; }
        private void Record(string kind, string procedure, object? parameters)
        {
            if (Failure is not null) throw Failure;
            Kind = kind; Procedure = procedure; Parameters = parameters;
        }
    }
}
