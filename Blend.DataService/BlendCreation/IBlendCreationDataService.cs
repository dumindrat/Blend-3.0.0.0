using System;
using System.Collections.Generic;
using Blend.DataService.Documents;

namespace Blend.DataService.BlendCreation;

public interface IBlendCreationDataService
{
    IReadOnlyList<BlendRecord> GetBlends(string search, int companyId);
    IReadOnlyList<BlendRecord> GetBlendsByContractAndStandard(int contractId, int standardId);
    IReadOnlyList<BlendDetailRecord> GetBlendDetails(long blendId);
    BlendHeaderRecord? GetBlendInfo(long blendId);
    BlendCloseSummaryRecord? GetBlendCloseSummary(long blendId);
    IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long blendId);
    IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long blendId);
    IReadOnlyList<BlendAllocationRecord> GetAllocations(long blendId, string itemType);
    IReadOnlyList<BlendAllocationRecord> GetAllocationsByBoxNo(string boxNo);
    IReadOnlyList<StraightLineStockRecord> SearchStraightLineStock(string search, int companyId, string searchBy);
    IReadOnlyList<StraightLineStockRecord> GetStraightLineStockByBoxNo(string boxNo);
    IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId);
    IReadOnlyList<BlendQuickSearchRecord> GetQuickSearchItems();
    string CreateBlend(BlendRecord blend, Func<DocumentRecord, string> formatDocumentNumber);
    void UpdateBlend(BlendRecord blend);
    void DeleteBlend(long blendId);
    void AddItem(BlendItemRecord item);
    void RemoveItem(BlendItemRecord item);
    void SetTeaBoard(long blendId, string user, bool enabled);
}
