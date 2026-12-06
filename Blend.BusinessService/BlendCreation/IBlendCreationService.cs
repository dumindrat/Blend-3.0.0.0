using Blend.DataService.BlendCreation;

namespace Blend.BusinessService.BlendCreation;

public interface IBlendCreationService
{
    IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId);
    IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId);
    BlendDetails GetBlendById(long id);
    BlendHeaderRecord? GetBlendInfoById(long id);
    BlendTraceSummary GetBlendTraceSummary(long id);
    IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long id);
    IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long id);
    IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsById(long id, string itemType);
    IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsByBoxNo(string boxNo);
    IReadOnlyList<StraightLineStockRecord> GetStraightLineStock(string search, int companyId, string? searchBy);
    StraightLineStockGroup? GetStraightLineStockByBoxNo(string boxNo);
    IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId);
    IReadOnlyList<BlendQuickSearchRecord> GetBlendQuickSearchItems();
    string CreateBlend(BlendRecord blend);
    void UpdateBlend(BlendRecord blend);
    void DeleteBlend(long blendId);
    void AddItem(BlendItemRecord item);
    void RemoveItem(BlendItemRecord item);
    void EnableTeaBoard(long blendId, string user);
    void DisableTeaBoard(long blendId, string user);
}

public sealed record BlendDetails(IReadOnlyList<BlendDetailRecord> Items, decimal Quantity, decimal AverageRate);
public sealed record BlendTraceGroup(string Name, IReadOnlyList<BlendDetailRecord> Items, decimal Quantity, decimal Value);
public sealed record BlendTraceSummary(BlendCloseSummaryRecord? CloseInfo, IReadOnlyList<BlendTraceGroup> Groups, IReadOnlyList<BlendAllocationRecord> Allocations);
public sealed record StraightLineStockGroup(StraightLineStockRecord? First, StraightLineStockRecord? Repeated);
