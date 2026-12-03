using Blend.BusinessService.Reports.Blend;
using Blend.DataService.Reports.Blend;

namespace Blend.BusinessService.Tests.Reports.Blend;

[TestClass]
public sealed class BlendReportServiceTests
{
    [TestMethod]
    public void ReportsPassBlendIdAndMapFields()
    {
        var data = new FakeData();
        var service = new BlendReportService(data);

        var sheet = service.GetBlendSheet(5);
        Assert.AreEqual(5, data.BlendId);
        Assert.AreEqual(1, sheet.Count);
        Assert.AreEqual("Lot", sheet[0].LotNo);
        Assert.AreEqual(2.5m, sheet[0].Qty);
        Assert.AreEqual(9L, sheet[0].Id);

        var param = service.GetBlendSheetParam(6);
        Assert.AreEqual(6, data.BlendId);
        Assert.AreEqual("B-1", param!.BlendNo);
        Assert.AreEqual(3.5m, param.ExportQty);
        Assert.IsTrue(param.IsClosed);

        var canister = service.GetBlendCanister(7);
        Assert.AreEqual(7, data.BlendId);
        Assert.AreEqual("Std", canister.Single().Standard);
    }

    [TestMethod]
    public void MissingParamReturnsNull()
    {
        var service = new BlendReportService(new FakeData { NoParam = true });
        Assert.IsNull(service.GetBlendSheetParam(1));
    }

    [TestMethod]
    public void InvalidBlendIdIsRejected()
    {
        var service = new BlendReportService(new FakeData());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetBlendSheet(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetBlendSheetParam(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetBlendCanister(0));
    }

    private sealed class FakeData : IBlendReportDataService
    {
        public int BlendId { get; private set; }
        public bool NoParam { get; init; }

        public IReadOnlyList<BlendSheetRecord> GetBlendSheet(int blendId)
        {
            BlendId = blendId;
            return [new BlendSheetRecord { Id = 9, LotNo = "Lot", Qty = 2.5m }];
        }

        public BlendSheetParamRecord? GetBlendSheetParam(int blendId)
        {
            BlendId = blendId;
            return NoParam ? null : new BlendSheetParamRecord { BlendNo = "B-1", ExportQty = 3.5m, IsClosed = true };
        }

        public IReadOnlyList<BlendCanisterRecord> GetBlendCanister(int blendId)
        {
            BlendId = blendId;
            return [new BlendCanisterRecord { Standard = "Std" }];
        }
    }
}
