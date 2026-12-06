using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Blend.DataService.Documents;
using Blend.DataService.Mapping;
using Dapper;

namespace Blend.DataService.BlendCreation;

public sealed class BlendCreationDataService : IBlendCreationDataService
{
    private readonly IStoredProcedureMapper _mapper;
    private readonly Func<IDbConnection> _connectionFactory;

    public BlendCreationDataService(IStoredProcedureMapper mapper, Func<IDbConnection> connectionFactory)
    {
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public IReadOnlyList<BlendRecord> GetBlends(string search, int companyId) =>
        _mapper.Query<BlendRecord>("trn_BlendGet", new { blendNo = search, CompanyId = companyId });
    public IReadOnlyList<BlendRecord> GetBlendsByContractAndStandard(int contractId, int standardId) =>
        _mapper.Query<BlendRecord>("trn_BlendGetByContractAndStandard", new { ContractId = contractId, StandardId = standardId });
    public IReadOnlyList<BlendDetailRecord> GetBlendDetails(long blendId) =>
        _mapper.Query<BlendDetailRecord>("trn_BlendDetailGetById", new { id = blendId });
    public BlendHeaderRecord? GetBlendInfo(long blendId) =>
        _mapper.QuerySingleOrDefault<BlendHeaderRecord>("trn_BlendInfoGetById", new { blendId });
    public BlendCloseSummaryRecord? GetBlendCloseSummary(long blendId) =>
        _mapper.QuerySingleOrDefault<BlendCloseSummaryRecord>("trn_BlendCategorizeGetByBlendId", new { blendId });
    public IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long blendId) =>
        _mapper.Query<BlendExportStraightLineRecord>("trn_DownloadAsycudaDataL", new { BlendId = blendId });
    public IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long blendId) =>
        _mapper.Query<BlendExportBalanceRecord>("trn_DownloadAsycudaDataB", new { BlendId = blendId });
    public IReadOnlyList<BlendAllocationRecord> GetAllocations(long blendId, string itemType) =>
        _mapper.Query<BlendAllocationRecord>("trn_BlendAllocationsGetByBlendId", new { BlendId = blendId, ItemType = itemType });
    public IReadOnlyList<BlendAllocationRecord> GetAllocationsByBoxNo(string boxNo) =>
        _mapper.Query<BlendAllocationRecord>("trn_BlendAllocationsGetByBoxNo", new { BoxNo = boxNo });
    public IReadOnlyList<StraightLineStockRecord> SearchStraightLineStock(string search, int companyId, string searchBy)
    {
        switch (searchBy)
        {
            case "":
            case "BoxNo": return _mapper.Query<StraightLineStockRecord>("trn_TeaStockStraightLineSearch", new { serachString = search, searchType = 1, CompanyId = companyId });
            case "LotNo": return _mapper.Query<StraightLineStockRecord>("trn_TeaStockStraightLineSearchByLotNo", new { serachString = search, CompanyId = companyId });
            case "InvoiceNo": return _mapper.Query<StraightLineStockRecord>("trn_TeaStockStraightLineSearchByInvNo", new { serachString = search, CompanyId = companyId });
            default: throw new ArgumentException("Unsupported straight-line search type.", nameof(searchBy));
        }
    }
    public IReadOnlyList<StraightLineStockRecord> GetStraightLineStockByBoxNo(string boxNo) =>
        _mapper.Query<StraightLineStockRecord>("trn_TeaStockStraightGetByBoxNo", new { reservedNo = boxNo });
    public IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId) =>
        _mapper.Query<BlendStockRecord>("trn_TeaStockBlendSearch", new { serachString = search, CompanyId = companyId });
    public IReadOnlyList<BlendQuickSearchRecord> GetQuickSearchItems() => _mapper.Query<BlendQuickSearchRecord>("trn_BlendQuickSearchItems");

    public string CreateBlend(BlendRecord blend, Func<DocumentRecord, string> formatDocumentNumber)
    {
        if (blend is null) throw new ArgumentNullException(nameof(blend));
        if (formatDocumentNumber is null) throw new ArgumentNullException(nameof(formatDocumentNumber));
        return InTransaction((connection, transaction) =>
        {
            var number = blend.BlendNo;
            if (blend.IsAutoDocNo)
            {
                var docs = connection.Query<DocumentRecord>("SELECT DocNo, DocFormat, Prefix, DocType, CompanyId FROM documentno WITH (UPDLOCK, HOLDLOCK) WHERE DocType = 2 AND CompanyId = @CompanyId", new { blend.CompanyId }, transaction).ToArray();
                if (docs.Length != 1) throw new InvalidOperationException("Exactly one blend document number is required for the company.");
                number = formatDocumentNumber(docs[0]);
            }
            if (string.IsNullOrWhiteSpace(number) || number!.Length > 10)
                throw new InvalidOperationException("The blend number must contain at most 10 characters.");
            var parameters = new DynamicParameters(new { BlendNo = number, ContractId = blend.Contract, StandardId = blend.Standard, completeDate = blend.DateOfCompletion, ExpQty = blend.ExportQty, blend.User, blend.CompanyId });
            parameters.Add("lastId", dbType: DbType.Int32, direction: ParameterDirection.Output);
            Execute(connection, transaction, "trn_BlendInsert", parameters);
            var id = parameters.Get<int?>("lastId");
            if (!id.HasValue || id.Value <= 0) throw new InvalidOperationException("The blend insert did not return an ID.");
            Execute(connection, transaction, "trn_DocumentNoGenerate", new { doctypes = 2, blend.CompanyId });
            Execute(connection, transaction, "trn_BlendCategorizeInsert", new { BlendId = id.Value, LineQty = 0, Rate = 0, blend.User });
            Execute(connection, transaction, "trn_TeaStockInsert", new { stItemId = id.Value, stkItemName = number + " Blend Balance", stkName = number, stkItemType = "BB", stkPack = 0, stkQty = 0 });
            return number;
        });
    }

    public void UpdateBlend(BlendRecord blend)
    {
        if (blend is null) throw new ArgumentNullException(nameof(blend));
        _mapper.Execute("trn_BlendUpdate", new { BlendId = blend.Id, ContractId = blend.Contract, StandardId = blend.Standard, completeDate = blend.DateOfCompletion, ExpQty = blend.ExportQty, blend.User });
    }

    public void DeleteBlend(long blendId) => InTransaction((connection, transaction) =>
    {
        Execute(connection, transaction, "trn_BlendCategorizeDelete", new { BlendId = blendId });
        Execute(connection, transaction, "trn_BlendDelete", new { BlendId = blendId });
        Execute(connection, transaction, "trn_TeaStockDelete", new { StktemId = blendId, StockType = "BB" });
        return true;
    });

    public void AddItem(BlendItemRecord item) => ChangeItem(item, true);
    public void RemoveItem(BlendItemRecord item) => ChangeItem(item, false);

    private void ChangeItem(BlendItemRecord item, bool add)
    {
        if (item is null) throw new ArgumentNullException(nameof(item));
        if (item.BlendId <= 0 || item.StockId <= 0 || item.StockItemId <= 0 || string.IsNullOrWhiteSpace(item.User))
            throw new ArgumentException("A blend, stock identity and user are required.", nameof(item));
        if (add && (item.BlendQty <= 0 || item.Packs < 0 || string.IsNullOrWhiteSpace(item.ItemName)))
            throw new ArgumentException("A positive quantity, valid packs and item name are required.", nameof(item));
        if (!add && (item.BlendDetailId <= 0 || item.RowVersion is null || item.RowVersion.Length != 8))
            throw new ArgumentException("A blend detail ID and row version are required to remove an item.", nameof(item));
        InTransaction((connection, transaction) =>
        {
            var stock = connection.QuerySingleOrDefault<long?>("SELECT StockItemId FROM teastock WITH (UPDLOCK, HOLDLOCK) WHERE Id = @StockId", new { item.StockId }, transaction);
            if (stock != item.StockItemId) throw new InvalidOperationException("The stock item was not found or has changed.");
            var packs = item.Packs;
            var allocationQty = item.BlendQty;
            var itemName = item.ItemName;
            if (add)
                Execute(connection, transaction, "trn_BlendItemAdd", new { item.BlendId, StockItemId = item.StockId, item.ItemName, item.Packs, StockQty = item.BlendQty, item.User });
            else
            {
                var detail = connection.QuerySingleOrDefault<StoredAllocation>("SELECT ItemName, Packs, Qty FROM blend_detail WITH (UPDLOCK, HOLDLOCK) WHERE BlendDetailId = @BlendDetailId AND BlendId = @BlendId AND StockId = @StockId AND RowVersion = @RowVersion", item, transaction);
                if (detail is null) throw new InvalidOperationException("The blend item was not found or has changed; reload before removing it.");
                if (detail.Qty <= 0 || detail.Packs < 0 || string.IsNullOrWhiteSpace(detail.ItemName))
                    throw new InvalidOperationException("The stored blend allocation has invalid values.");
                packs = detail.Packs;
                allocationQty = detail.Qty;
                itemName = detail.ItemName;
                Execute(connection, transaction, "trn_BlendItemRemove", new { BlendDetId = item.BlendDetailId });
            }
            Execute(connection, transaction, add ? "trn_TeaStockRemove" : "trn_TeaStockUpdate", new { stkId = item.StockId, stkPacks = packs, stkQty = allocationQty });
            var qty = add ? allocationQty : -allocationQty;
            Execute(connection, transaction, "trn_BlendCategorizeUpdateLineQty", new { BBlendId = item.BlendId, BLineQty = qty });
            Execute(connection, transaction, "trn_TeaStockUpdateByStockIdAndType", new { stkItemId = item.BlendId, stkType = "BB", stkPacks = 0, stkQty = qty });
            var type = add ? 1 : -1;
            Execute(connection, transaction, "trn_BlendLogInsert", new { item.StockId, ItemName = itemName, Packs = packs, Qty = allocationQty, item.User, TransType = type, AllocatedBlend = item.BlendId });
            Execute(connection, transaction, "trn_BlendAdditionDeletion", new { item.StockId, item.BlendId, Packs = packs, Qty = allocationQty, TransType = type, CreateUser = item.User });
            return true;
        });
    }

    public void SetTeaBoard(long blendId, string user, bool enabled) =>
        _mapper.Execute(enabled ? "trn_BlendEnableTeaBoard" : "trn_BlendEnableFalseTeaBoard", new { BlendId = blendId, User = user });

    private static void Execute(IDbConnection connection, IDbTransaction transaction, string procedure, object? parameters = null) =>
        connection.Execute(procedure, parameters, transaction, commandType: CommandType.StoredProcedure);

    private sealed class StoredAllocation
    {
        public string? ItemName { get; set; }
        public decimal Packs { get; set; }
        public decimal Qty { get; set; }
    }

    private T InTransaction<T>(Func<IDbConnection, IDbTransaction, T> action)
    {
        using (var connection = _connectionFactory() ?? throw new InvalidOperationException("The connection factory returned no database connection."))
        {
            connection.Open();
            using (var transaction = connection.BeginTransaction())
            {
                var result = action(connection, transaction);
                transaction.Commit();
                return result;
            }
        }
    }
}
