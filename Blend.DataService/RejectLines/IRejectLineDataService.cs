using System.Collections.Generic;
using Blend.DataService.BlendCreation;

namespace Blend.DataService.RejectLines;

public interface IRejectLineDataService
{
    IReadOnlyList<StraightLineStockRecord> GetStraightLines(string search, int companyId);
    IReadOnlyList<LineAdjustmentRecord> GetAdjustments(int stockId, int companyId);
    void RequestRevert(int stockId, int adjustmentId, byte[] rowVersion, string reason, string user, int companyId);
    void SettlePayment(int stockId, int adjustmentId, byte[] rowVersion, string user, int companyId);
    void RejectLine(RejectLineRecord line, int companyId);
    void ShortLine(RejectLineRecord line, int companyId);
}
