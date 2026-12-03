using System.Collections.Generic;

namespace Blend.DataService.Reports.Blend;

public interface IBlendReportDataService
{
    IReadOnlyList<BlendSheetRecord> GetBlendSheet(int blendId);
    BlendSheetParamRecord? GetBlendSheetParam(int blendId);
    IReadOnlyList<BlendCanisterRecord> GetBlendCanister(int blendId);
}
