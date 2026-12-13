using Blend.BusinessService.RejectLines;
using Blend.DataService.BlendCreation;
using Blend.DataService.RejectLines;

namespace Blend.BusinessService.Tests.RejectLines;

[TestClass]
public sealed class RejectLineServiceTests
{
    private static StraightLineStockRecord Line() => new() { Id = 5, StockItemId = 9, Packs = 10, NetWeight = 20m, Qty = 150m, RowVersion = new byte[8] };

    [TestMethod]
    public void SearchNormalizesLegacyTokens()
    {
        var data = new FakeData();
        var service = new RejectLineService(data);
        service.GetRejectableLines("all", 2);
        Assert.AreEqual("", data.Search);
        service.GetRejectableLines("A~B", 2);
        Assert.AreEqual("A/B", data.Search);
        Assert.ThrowsExactly<ArgumentNullException>(() => service.GetRejectableLines(null!, 1));
    }

    [TestMethod]
    public void LimitsCapQtyToPacksAndStock()
    {
        var service = new RejectLineService(new FakeData());
        Assert.AreEqual(new RejectLineLimits(10, 100m), service.GetLimits(Line(), 5));
        Assert.AreEqual(new RejectLineLimits(10, 150m), service.GetLimits(Line(), 50));
    }

    [TestMethod]
    public void ValidRequestMapsToDataRecord()
    {
        var data = new FakeData();
        var result = new RejectLineService(data).RejectLine(new RejectLineRequest(Line(), 5, 100m, " Damp ", " op "), 3);
        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual(3, data.CompanyId);
        Assert.AreEqual(9, data.Rejected!.PurchaseId);
        Assert.AreEqual(5, data.Rejected.StockId);
        Assert.AreEqual("Damp", data.Rejected.Reason);
        Assert.AreEqual("op", data.Rejected.User);
    }

    [TestMethod]
    public void InvalidRequestsFailWithoutCallingData()
    {
        var data = new FakeData();
        var service = new RejectLineService(data);
        var bad = new[]
        {
            new RejectLineRequest(Line(), 0, 10m, "r", "u"),
            new RejectLineRequest(Line(), 1, 0m, "r", "u"),
            new RejectLineRequest(Line(), 1, 10m, " ", "u"),
            new RejectLineRequest(Line(), 1, 10m, "r", " "),
            new RejectLineRequest(Line(), 11, 10m, "r", "u"),
            new RejectLineRequest(Line(), 5, 100.01m, "r", "u"),
            new RejectLineRequest(Line(), 1.005m, 1m, "r", "u"),
            new RejectLineRequest(new StraightLineStockRecord { Id = 5, StockItemId = 9, Packs = 10, NetWeight = 20, Qty = 150 }, 1, 1m, "r", "u")
        };
        foreach (var request in bad) Assert.IsFalse(service.RejectLine(request, 1).Succeeded);
        Assert.IsNull(data.Rejected);
    }

    [TestMethod]
    public void StaleLineBecomesFailureButOtherErrorsPropagate()
    {
        var service = new RejectLineService(new FakeData { Error = new InvalidOperationException("The stock line was not found.") });
        Assert.IsFalse(service.RejectLine(new RejectLineRequest(Line(), 1, 10m, "r", "u"), 1).Succeeded);
        var broken = new RejectLineService(new FakeData { Error = new InvalidOperationException("db down") });
        Assert.ThrowsExactly<InvalidOperationException>(() => broken.RejectLine(new RejectLineRequest(Line(), 1, 10m, "r", "u"), 1));
    }

    [TestMethod]
    public void ShortDerivesPacksFromQuantityAndValidates()
    {
        var data = new FakeData();
        var service = new RejectLineService(data);
        Assert.AreEqual(3m, service.GetShortPacks(Line(), 41m));
        Assert.AreEqual(10m, service.GetShortPacks(Line(), 500m));
        Assert.AreEqual(0m, service.GetShortPacks(Line(), 0));
        Assert.IsTrue(service.ShortLine(new ShortLineRequest(Line(), 41m, " Short ", " op "), 3).Succeeded);
        Assert.AreEqual(3m, data.Shorted!.Packs);
        Assert.AreEqual(41m, data.Shorted.Qty);
        Assert.AreEqual(9, data.Shorted.PurchaseId);
        Assert.AreEqual(3, data.CompanyId);
        Assert.IsNull(data.Rejected);
        data.Shorted = null;
        foreach (var bad in new[]
        {
            new ShortLineRequest(Line(), 0m, "r", "u"),
            new ShortLineRequest(Line(), 150.01m, "r", "u"),
            new ShortLineRequest(Line(), 1.005m, "r", "u"),
            new ShortLineRequest(Line(), 1m, " ", "u"),
            new ShortLineRequest(Line(), 1m, "r", " ")
        })
            Assert.IsFalse(service.ShortLine(bad, 1).Succeeded);
        Assert.IsNull(data.Shorted);
        Assert.IsFalse(new RejectLineService(new FakeData { Error = new InvalidOperationException("The stock line changed.") }).ShortLine(new ShortLineRequest(Line(), 1m, "r", "u"), 1).Succeeded);
    }

    private sealed class FakeData : IRejectLineDataService
    {
        public string? Search;
        public int CompanyId;
        public RejectLineRecord? Rejected;
        public Exception? Error;

        public IReadOnlyList<StraightLineStockRecord> GetStraightLines(string search, int companyId) { Search = search; return []; }

        public void RejectLine(RejectLineRecord line, int companyId)
        {
            if (Error is not null) throw Error;
            Rejected = line;
            CompanyId = companyId;
        }

        public RejectLineRecord? Shorted;

        public void ShortLine(RejectLineRecord line, int companyId)
        {
            if (Error is not null) throw Error;
            Shorted = line;
            CompanyId = companyId;
        }
    }
}
