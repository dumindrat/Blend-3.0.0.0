using Blend.DataService.BlendCreation;
using Blend.DataService.RejectLines;

namespace Blend.BusinessService.RejectLines;

public interface IRejectLineService
{
    IReadOnlyList<StraightLineStockRecord> GetRejectableLines(string search, int companyId);
    IReadOnlyList<LineAdjustmentRecord> GetAdjustments(int stockId, int companyId);
    BusinessOperationResult RequestRevert(int stockId, LineAdjustmentRecord adjustment, string reason, string user, int companyId);
    BusinessOperationResult SettlePayment(int stockId, LineAdjustmentRecord adjustment, string user, int companyId);
    RejectLineLimits GetLimits(StraightLineStockRecord line, decimal packs);
    decimal GetShortPacks(StraightLineStockRecord line, decimal qty);
    BusinessOperationResult RejectLine(RejectLineRequest request, int companyId);
    BusinessOperationResult ShortLine(ShortLineRequest request, int companyId);
}

public sealed record RejectLineLimits(decimal MaxPacks, decimal MaxQty);

public sealed record RejectLineRequest(StraightLineStockRecord Line, decimal Packs, decimal Qty, string Reason, string User);

public sealed record ShortLineRequest(StraightLineStockRecord Line, decimal Qty, string Reason, string User);
