using System;
using System.Collections.Generic;
using System.Data;
using Blend.DataService.BlendCreation;
using Blend.DataService.Mapping;
using Dapper;

namespace Blend.DataService.RejectLines;

public sealed class RejectLineDataService : IRejectLineDataService
{
    private readonly IStoredProcedureMapper _mapper;
    private readonly Func<IDbConnection> _connectionFactory;

    public RejectLineDataService(IStoredProcedureMapper mapper, Func<IDbConnection> connectionFactory)
    {
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public IReadOnlyList<StraightLineStockRecord> GetStraightLines(string search, int companyId)
    {
        if (search is null) throw new ArgumentNullException(nameof(search));
        if (companyId <= 0) throw new ArgumentOutOfRangeException(nameof(companyId));
        var searchText = search == "all" ? string.Empty : search;
        if (searchText.Length > 10) throw new ArgumentException("The box search must be at most 10 characters.", nameof(search));
        return _mapper.Query<StraightLineStockRecord>("trn_StraightLineSearchForAdjustments", new { searchstr = searchText, CompanyId = companyId });
    }

    public IReadOnlyList<LineAdjustmentRecord> GetAdjustments(int stockId, int companyId)
    {
        if (stockId <= 0) throw new ArgumentOutOfRangeException(nameof(stockId));
        if (companyId <= 0) throw new ArgumentOutOfRangeException(nameof(companyId));
        using (var connection = _connectionFactory() ?? throw new InvalidOperationException("The connection factory returned no database connection."))
        {
            return connection.Query<LineAdjustmentRecord>("""
                SELECT a.Id AS AdjustmentId, a.Packs, a.Qty,
                    CASE WHEN a.AdjustmentType = 1 THEN 'Reject' ELSE 'Short' END AS AdjustmentType,
                    a.Reason, CASE a.Status WHEN 0 THEN 'Default' WHEN 1 THEN 'Cancellation Request'
                        WHEN 2 THEN 'Cancellation Approved' WHEN 3 THEN 'Payment Settled' ELSE 'NA' END AS Status,
                    a.Status AS StatusId, a.RowVersion, a.CreateUser AS [User]
                FROM lineadjustment a
                INNER JOIN teastock s ON s.Id = a.StockId AND s.StockItemId = a.PurchaseId
                INNER JOIN purchase_detail p ON p.Id = s.StockItemId
                INNER JOIN purchase_header h ON h.Id = p.SaleId
                WHERE a.StockId = @StockId AND h.CompanyId = @CompanyId AND s.ItemType = 'L'
                ORDER BY a.Id DESC
                """, new { StockId = stockId, CompanyId = companyId }).AsList();
        }
    }

    public void RequestRevert(int stockId, int adjustmentId, byte[] rowVersion, string reason, string user, int companyId)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 45) throw new ArgumentException("A reason of at most 45 characters is required.", nameof(reason));
        UpdateAdjustment(stockId, adjustmentId, rowVersion, user, companyId, (connection, transaction) =>
        {
            connection.Execute("trn_LineAdjustmentCancelRequestInsert", new { adjId = adjustmentId, reason, user, rowVersion }, transaction, commandType: CommandType.StoredProcedure);
            connection.Execute("trn_LineAdjustmentUpdate", new { adjustmentId, reason, user }, transaction, commandType: CommandType.StoredProcedure);
        });
    }

    public void SettlePayment(int stockId, int adjustmentId, byte[] rowVersion, string user, int companyId) =>
        UpdateAdjustment(stockId, adjustmentId, rowVersion, user, companyId, (connection, transaction) =>
            connection.Execute("trn_LineAdjustmentPaymentSettle", new { Id = adjustmentId, User = user }, transaction, commandType: CommandType.StoredProcedure));

    private void UpdateAdjustment(int stockId, int adjustmentId, byte[] rowVersion, string user, int companyId, Action<IDbConnection, IDbTransaction> update)
    {
        if (stockId <= 0) throw new ArgumentOutOfRangeException(nameof(stockId));
        if (adjustmentId <= 0) throw new ArgumentOutOfRangeException(nameof(adjustmentId));
        if (companyId <= 0) throw new ArgumentOutOfRangeException(nameof(companyId));
        if (rowVersion is null || rowVersion.Length != 8) throw new ArgumentException("A valid row version is required.", nameof(rowVersion));
        if (string.IsNullOrWhiteSpace(user) || user.Length > 45) throw new ArgumentException("A user of at most 45 characters is required.", nameof(user));
        using (var connection = _connectionFactory() ?? throw new InvalidOperationException("The connection factory returned no database connection."))
        {
            connection.Open();
            using (var transaction = connection.BeginTransaction())
            {
                var id = connection.QuerySingleOrDefault<int?>("""
                    SELECT a.Id FROM lineadjustment a WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN teastock s WITH (HOLDLOCK) ON s.Id = a.StockId AND s.StockItemId = a.PurchaseId
                    INNER JOIN purchase_detail p WITH (HOLDLOCK) ON p.Id = s.StockItemId
                    INNER JOIN purchase_header h WITH (HOLDLOCK) ON h.Id = p.SaleId
                    WHERE a.Id = @AdjustmentId AND a.StockId = @StockId AND h.CompanyId = @CompanyId
                        AND s.ItemType = 'L' AND a.Status = 0 AND a.RowVersion = @RowVersion
                    """, new { AdjustmentId = adjustmentId, StockId = stockId, CompanyId = companyId, RowVersion = rowVersion }, transaction);
                if (!id.HasValue) throw new InvalidOperationException("The adjustment was not found, has changed, or is no longer available. Reload the details.");
                update(connection, transaction);
                transaction.Commit();
            }
        }
    }

    public void RejectLine(RejectLineRecord line, int companyId) => Adjust(line, companyId, 1);

    public void ShortLine(RejectLineRecord line, int companyId) => Adjust(line, companyId, 2);

    private void Adjust(RejectLineRecord line, int companyId, int adjustmentType)
    {
        if (line is null) throw new ArgumentNullException(nameof(line));
        if (companyId <= 0) throw new ArgumentOutOfRangeException(nameof(companyId));
        if (line.PurchaseId <= 0 || line.StockId <= 0 || line.RowVersion is null || line.RowVersion.Length != 8 ||
            string.IsNullOrWhiteSpace(line.User) || line.User!.Length > 45 || string.IsNullOrWhiteSpace(line.Reason) || line.Reason!.Length > 45 ||
            line.Packs <= 0 || line.Qty <= 0 || line.Packs > 9999999999999999.99m || line.Qty > 9999999999999999.99m ||
            decimal.Round(line.Packs, 2) != line.Packs || decimal.Round(line.Qty, 2) != line.Qty)
            throw new ArgumentException("Valid purchase and stock IDs, row version, user, reason, packs and quantity are required.", nameof(line));

        using (var connection = _connectionFactory() ?? throw new InvalidOperationException("The connection factory returned no database connection."))
        {
            connection.Open();
            using (var transaction = connection.BeginTransaction())
            {
                var stockId = connection.QuerySingleOrDefault<int?>("""
                    SELECT s.Id FROM teastock s WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN purchase_detail p WITH (UPDLOCK, HOLDLOCK) ON p.Id = s.StockItemId
                    INNER JOIN purchase_header h WITH (HOLDLOCK) ON h.Id = p.SaleId
                    WHERE s.Id = @StockId AND p.Id = @PurchaseId AND h.CompanyId = @CompanyId
                        AND s.ItemType = 'L' AND p.IsVoid = 0 AND s.RowVersion = @RowVersion
                        AND s.Packs >= @Packs AND s.Qty >= @Qty
                    """, new { line.StockId, line.PurchaseId, CompanyId = companyId, line.RowVersion, line.Packs, line.Qty }, transaction);
                if (!stockId.HasValue) throw new InvalidOperationException("The stock line was not found, has changed, or has insufficient stock; reload before adjusting it.");

                connection.Execute("trn_LineAdjustmentInsert", new { line.PurchaseId, line.StockId, line.Packs, line.Qty, adjustmentType, line.Reason, line.User, line.RowVersion }, transaction, commandType: CommandType.StoredProcedure);
                connection.Execute("trn_TeaStockRemove", new { stkId = line.StockId, stkPacks = line.Packs, stkQty = line.Qty }, transaction, commandType: CommandType.StoredProcedure);
                transaction.Commit();
            }
        }
    }
}
