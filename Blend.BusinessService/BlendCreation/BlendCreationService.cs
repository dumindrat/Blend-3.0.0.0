using Blend.BusinessService.Documents;
using Blend.DataService.BlendCreation;

namespace Blend.BusinessService.BlendCreation;

public sealed class BlendCreationService : IBlendCreationService
{
    private readonly IBlendCreationDataService _dataService;

    public BlendCreationService(IBlendCreationDataService dataService) =>
        _dataService = dataService ?? throw new ArgumentNullException(nameof(dataService));

    public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId)
    {
        ArgumentNullException.ThrowIfNull(search);
        ValidateId(companyId, nameof(companyId));
        var blends = _dataService.GetBlends(search == "all" ? string.Empty : search, companyId);
        foreach (var blend in blends) blend.CompanyId = companyId;
        return blends;
    }

    public IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId)
    {
        ValidateId(contractId, nameof(contractId));
        ValidateId(standardId, nameof(standardId));
        return _dataService.GetBlendsByContractAndStandard(contractId, standardId);
    }

    public BlendDetails GetBlendById(long id)
    {
        ValidateId(id, nameof(id));
        var details = _dataService.GetBlendDetails(id);
        var quantity = details.Sum(item => item.Qty);
        var value = details.Sum(item => item.Value);
        return new BlendDetails(details, quantity, quantity == 0 || value == 0 ? 0 : decimal.Round(value / quantity, 2));
    }

    public BlendHeaderRecord? GetBlendInfoById(long id)
    {
        ValidateId(id, nameof(id));
        return _dataService.GetBlendInfo(id);
    }

    public BlendTraceSummary GetBlendTraceSummary(long id)
    {
        ValidateId(id, nameof(id));
        var closeInfo = _dataService.GetBlendCloseSummary(id);
        var items = _dataService.GetBlendDetails(id);
        static BlendTraceGroup Group(string name, IEnumerable<BlendDetailRecord> source)
        {
            var rows = source.ToArray();
            return new(name, rows, rows.Sum(item => item.Qty), rows.Sum(item => item.Value));
        }
        // Preserve the legacy MS/OL predicate, including its operator precedence.
        var groups = new[]
        {
            Group("MS-OL", items.Where(item => item.SaleType == "MS" || item.SaleType == "OL" && item.ItemType == "L")),
            Group("PS", items.Where(item => item.SaleType == "PS" && item.ItemType == "L")),
            Group("BL", items.Where(item => item.ItemType != "L"))
        };
        var allocations = _dataService.GetAllocations(id, "BB").Concat(_dataService.GetAllocations(id, "STDBG")).ToArray();
        return new(closeInfo, groups, allocations);
    }

    public IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long id)
    {
        ValidateId(id, nameof(id));
        return _dataService.GetBlendExportStraightLines(id);
    }

    public IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long id)
    {
        ValidateId(id, nameof(id));
        return _dataService.GetBlendExportBalances(id);
    }

    public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsById(long id, string itemType)
    {
        ValidateId(id, nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(itemType);
        return _dataService.GetAllocations(id, itemType);
    }

    public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsByBoxNo(string boxNo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(boxNo);
        return _dataService.GetAllocationsByBoxNo(boxNo);
    }

    public IReadOnlyList<StraightLineStockRecord> GetStraightLineStock(string search, int companyId, string? searchBy)
    {
        ArgumentNullException.ThrowIfNull(search);
        ValidateId(companyId, nameof(companyId));
        return _dataService.SearchStraightLineStock(search == "all" ? string.Empty : search.Replace('~', '/'), companyId, searchBy ?? string.Empty);
    }

    public StraightLineStockGroup? GetStraightLineStockByBoxNo(string boxNo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(boxNo);
        var records = _dataService.GetStraightLineStockByBoxNo(boxNo);
        if (records.Count == 0) return null;
        return new StraightLineStockGroup(records.SingleOrDefault(item => !item.IsRepeated), records.SingleOrDefault(item => item.IsRepeated));
    }

    public IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId)
    {
        ArgumentNullException.ThrowIfNull(search);
        ValidateId(companyId, nameof(companyId));
        return _dataService.GetBlendStock(search == "all" ? string.Empty : search, companyId);
    }

    public IReadOnlyList<BlendQuickSearchRecord> GetBlendQuickSearchItems() => _dataService.GetQuickSearchItems();

    public string CreateBlend(BlendRecord blend)
    {
        ValidateBlend(blend, false);
        return _dataService.CreateBlend(blend, DocumentService.FormatDocumentNumber);
    }

    public void UpdateBlend(BlendRecord blend)
    {
        ValidateBlend(blend, true);
        _dataService.UpdateBlend(blend);
    }

    public void DeleteBlend(long blendId)
    {
        ValidateId(blendId, nameof(blendId));
        _dataService.DeleteBlend(blendId);
    }

    public void AddItem(BlendItemRecord item) => _dataService.AddItem(item);
    public void RemoveItem(BlendItemRecord item) => _dataService.RemoveItem(item);
    public void EnableTeaBoard(long blendId, string user) => SetTeaBoard(blendId, user, true);
    public void DisableTeaBoard(long blendId, string user) => SetTeaBoard(blendId, user, false);

    private void SetTeaBoard(long blendId, string user, bool enabled)
    {
        ValidateId(blendId, nameof(blendId));
        ArgumentException.ThrowIfNullOrWhiteSpace(user);
        _dataService.SetTeaBoard(blendId, user, enabled);
    }

    private static void ValidateBlend(BlendRecord blend, bool update)
    {
        ArgumentNullException.ThrowIfNull(blend);
        ArgumentException.ThrowIfNullOrWhiteSpace(blend.User);
        ArgumentException.ThrowIfNullOrWhiteSpace(blend.DateOfCompletion);
        ValidateId(blend.Contract, nameof(blend.Contract));
        ValidateId(blend.Standard, nameof(blend.Standard));
        if (update) ValidateId(blend.Id, nameof(blend.Id));
        else
        {
            ValidateId(blend.CompanyId, nameof(blend.CompanyId));
            if (!blend.IsAutoDocNo) ArgumentException.ThrowIfNullOrWhiteSpace(blend.BlendNo);
        }
        if (blend.ExportQty < 0) throw new ArgumentOutOfRangeException(nameof(blend), "Export quantity cannot be negative.");
    }

    private static void ValidateId(long id, string name)
    {
        if (id <= 0 || id > int.MaxValue) throw new ArgumentOutOfRangeException(name);
    }
}
