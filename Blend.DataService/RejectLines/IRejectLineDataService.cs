using System.Collections.Generic;
using Blend.DataService.BlendCreation;

namespace Blend.DataService.RejectLines;

public interface IRejectLineDataService
{
    IReadOnlyList<StraightLineStockRecord> GetStraightLines(string search, int companyId);
    void RejectLine(RejectLineRecord line, int companyId);
    void ShortLine(RejectLineRecord line, int companyId);
}
