using Blend.DataService.BlendCreation;

namespace Blend.BusinessService.RejectLines;

public interface IRejectLineService
{
    IReadOnlyList<StraightLineStockRecord> GetRejectableLines(string search, int companyId);
    RejectLineLimits GetLimits(StraightLineStockRecord line, decimal packs);
    decimal GetShortPacks(StraightLineStockRecord line, decimal qty);
    BusinessOperationResult RejectLine(RejectLineRequest request, int companyId);
    BusinessOperationResult ShortLine(ShortLineRequest request, int companyId);
}

public sealed record RejectLineLimits(decimal MaxPacks, decimal MaxQty);

public sealed record RejectLineRequest(StraightLineStockRecord Line, decimal Packs, decimal Qty, string Reason, string User);

public sealed record ShortLineRequest(StraightLineStockRecord Line, decimal Qty, string Reason, string User);
