namespace Blend.BusinessService.Reports.Blend;

public interface IBlendReportService
{
    IReadOnlyList<BlendSheet> GetBlendSheet(int blendId);
    BlendSheetParam? GetBlendSheetParam(int blendId);
    IReadOnlyList<BlendCanister> GetBlendCanister(int blendId);
}
