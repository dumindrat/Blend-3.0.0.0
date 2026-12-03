using System;
using System.Collections.Generic;
using Blend.DataService.Mapping;

namespace Blend.DataService.Reports.Blend;

public sealed class BlendReportDataService : IBlendReportDataService
{
    private readonly IStoredProcedureMapper _mapper;

    public BlendReportDataService(IStoredProcedureMapper mapper)
    {
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
    }

    public IReadOnlyList<BlendSheetRecord> GetBlendSheet(int blendId) =>
        _mapper.Query<BlendSheetRecord>("rpt_BlendSheet", new { blndId = blendId });

    public BlendSheetParamRecord? GetBlendSheetParam(int blendId) =>
        _mapper.QuerySingleOrDefault<BlendSheetParamRecord>("rpt_BlendSheetParam", new { blndId = blendId });

    public IReadOnlyList<BlendCanisterRecord> GetBlendCanister(int blendId) =>
        _mapper.Query<BlendCanisterRecord>("rpt_BlendCanister", new { BlendId = blendId });
}
