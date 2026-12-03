using Blend.DataService.Reports.Blend;

namespace Blend.BusinessService.Reports.Blend;

public sealed class BlendReportService : IBlendReportService
{
    private readonly IBlendReportDataService _dataService;

    public BlendReportService(IBlendReportDataService dataService) =>
        _dataService = dataService ?? throw new ArgumentNullException(nameof(dataService));

    public IReadOnlyList<BlendSheet> GetBlendSheet(int blendId)
    {
        ValidateBlendId(blendId);
        return _dataService.GetBlendSheet(blendId).Select(record => new BlendSheet
        {
            Id = record.Id, ItemName = record.ItemName, ItemType = record.ItemType, LotNo = record.LotNo,
            Invoice = record.Invoice, BrokerCode = record.BrokerCode, GardenMark = record.GardenMark,
            SaleDate = record.SaleDate, SaleCode = record.SaleCode, SaleType = record.SaleType, Grade = record.Grade,
            Standard = record.Standard, TeaCertificates = record.TeaCertificates, Packs = record.Packs,
            NetWeight = record.NetWeight, Qty = record.Qty, Rate = record.Rate, Value = record.Value, TinNo = record.TinNo
        }).ToArray();
    }

    public BlendSheetParam? GetBlendSheetParam(int blendId)
    {
        ValidateBlendId(blendId);
        var record = _dataService.GetBlendSheetParam(blendId);
        return record is null ? null : new BlendSheetParam
        {
            ContractName = record.ContractName, StandardName = record.StandardName, BlendNo = record.BlendNo,
            DateOfCompletion = record.DateOfCompletion, ClosedRate = record.ClosedRate, ExportQty = record.ExportQty,
            BB = record.BB, BG = record.BG, STDBG = record.STDBG, BL = record.BL,
            IsClosed = record.IsClosed, IsConverted = record.IsConverted, TrialVersion = record.TrialVersion
        };
    }

    public IReadOnlyList<BlendCanister> GetBlendCanister(int blendId)
    {
        ValidateBlendId(blendId);
        return _dataService.GetBlendCanister(blendId).Select(record => new BlendCanister
        {
            BlendNo = record.BlendNo, StockType = record.StockType, Standard = record.Standard,
            StockQty = record.StockQty, Rate = record.Rate
        }).ToArray();
    }

    private static void ValidateBlendId(int blendId)
    {
        if (blendId <= 0) throw new ArgumentOutOfRangeException(nameof(blendId));
    }
}
