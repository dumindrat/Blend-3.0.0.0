using Blend.DataService.BlendCreation;
using Blend.DataService.RejectLines;

namespace Blend.BusinessService.RejectLines;

public sealed class RejectLineService : IRejectLineService
{
    private const decimal MaxValue = 9999999999999999.99m;
    private readonly IRejectLineDataService _data;

    public RejectLineService(IRejectLineDataService data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    public IReadOnlyList<StraightLineStockRecord> GetRejectableLines(string search, int companyId)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        var text = search.Trim();
        text = string.Equals(text, "all", StringComparison.OrdinalIgnoreCase) ? string.Empty : text.Replace('~', '/');
        return _data.GetStraightLines(text, companyId);
    }

    public IReadOnlyList<LineAdjustmentRecord> GetAdjustments(int stockId, int companyId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stockId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        return _data.GetAdjustments(stockId, companyId);
    }

    public BusinessOperationResult RequestRevert(int stockId, LineAdjustmentRecord adjustment, string reason, string user, int companyId)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length == 0 || trimmedReason.Length > 45) return BusinessOperationResult.Failure("A reason of at most 45 characters is required.");
        return UpdateHistory(stockId, adjustment, user, companyId, (version, actor) => _data.RequestRevert(stockId, adjustment.AdjustmentId, version, trimmedReason, actor, companyId));
    }

    public BusinessOperationResult SettlePayment(int stockId, LineAdjustmentRecord adjustment, string user, int companyId) =>
        UpdateHistory(stockId, adjustment, user, companyId, (version, actor) => _data.SettlePayment(stockId, adjustment.AdjustmentId, version, actor, companyId));

    private static BusinessOperationResult UpdateHistory(int stockId, LineAdjustmentRecord adjustment, string user, int companyId, Action<byte[], string> update)
    {
        ArgumentNullException.ThrowIfNull(adjustment);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        var actor = user?.Trim() ?? string.Empty;
        if (stockId <= 0 || adjustment.AdjustmentId <= 0 || adjustment.StatusId != 0 || adjustment.RowVersion is not { Length: 8 })
            return BusinessOperationResult.Failure("The adjustment is unavailable or has changed. Reload the details.");
        if (actor.Length == 0 || actor.Length > 45) return BusinessOperationResult.Failure("A user of at most 45 characters is required.");
        try { update(adjustment.RowVersion, actor); return BusinessOperationResult.Success(); }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("The adjustment was not found", StringComparison.Ordinal)) { return BusinessOperationResult.Failure(ex.Message); }
    }

    // Mirrors the legacy reject screen: packs are capped to the line's packs, qty to packs x net weight and stock qty.
    public RejectLineLimits GetLimits(StraightLineStockRecord line, decimal packs)
    {
        ArgumentNullException.ThrowIfNull(line);
        var maxPacks = Math.Max(line.Packs, 0);
        var effectivePacks = Math.Min(Math.Max(packs, 0), maxPacks);
        var maxQty = Math.Min(effectivePacks * line.NetWeight, line.Qty ?? 0);
        return new RejectLineLimits(maxPacks, Math.Round(Math.Max(maxQty, 0), 2));
    }

    // Legacy short screen: packs follow the quantity entered, rounded up and capped to the line's packs.
    public decimal GetShortPacks(StraightLineStockRecord line, decimal qty)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (qty <= 0 || line.NetWeight <= 0) return 0;
        return Math.Min(Math.Ceiling(qty / line.NetWeight), Math.Max(line.Packs, 0));
    }

    public BusinessOperationResult ShortLine(ShortLineRequest request, int companyId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Line);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);

        var line = request.Line;
        if (request.Qty <= 0) return BusinessOperationResult.Failure("Quantity must be greater than zero.");
        if (decimal.Round(request.Qty, 2) != request.Qty) return BusinessOperationResult.Failure("Quantity allows at most 2 decimal places.");
        if (request.Qty > line.Qty.GetValueOrDefault()) return BusinessOperationResult.Failure("Quantity cannot exceed the available quantity.");
        var packs = GetShortPacks(line, request.Qty);
        if (packs <= 0) return BusinessOperationResult.Failure("The line has no packs available to short.");
        return Adjust(line, packs, request.Qty, request.Reason, request.User, companyId, _data.ShortLine);
    }

    public BusinessOperationResult RejectLine(RejectLineRequest request, int companyId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Line);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);

        var line = request.Line;
        if (request.Packs <= 0) return BusinessOperationResult.Failure("Packs must be greater than zero.");
        if (request.Qty <= 0) return BusinessOperationResult.Failure("Quantity must be greater than zero.");
        if (decimal.Round(request.Packs, 2) != request.Packs || decimal.Round(request.Qty, 2) != request.Qty)
            return BusinessOperationResult.Failure("Packs and quantity allow at most 2 decimal places.");
        if (request.Packs > line.Packs) return BusinessOperationResult.Failure("Packs cannot exceed the available packs.");
        var limits = GetLimits(line, request.Packs);
        if (request.Qty > limits.MaxQty) return BusinessOperationResult.Failure("Quantity cannot exceed the available quantity for the packs entered.");
        return Adjust(line, request.Packs, request.Qty, request.Reason, request.User, companyId, _data.RejectLine);
    }

    private static BusinessOperationResult Adjust(StraightLineStockRecord line, decimal packs, decimal qty, string? reasonText, string? userText, int companyId, Action<RejectLineRecord, int> write)
    {
        var reason = reasonText?.Trim() ?? string.Empty;
        var user = userText?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(user)) return BusinessOperationResult.Failure("A user is required.");
        if (user.Length > 45) return BusinessOperationResult.Failure("The user must be at most 45 characters.");
        if (reason.Length == 0) return BusinessOperationResult.Failure("A reason is required.");
        if (reason.Length > 45) return BusinessOperationResult.Failure("The reason must be at most 45 characters.");
        if (packs > MaxValue || qty > MaxValue) return BusinessOperationResult.Failure("Packs or quantity is too large.");
        if (line.Id <= 0 || line.StockItemId <= 0 || line.Id > int.MaxValue || line.StockItemId > int.MaxValue)
            return BusinessOperationResult.Failure("The stock line is invalid.");
        if (line.RowVersion is not { Length: 8 }) return BusinessOperationResult.Failure("The stock line is missing its version; reload before continuing.");

        try
        {
            write(new RejectLineRecord
            {
                PurchaseId = (int)line.StockItemId,
                StockId = (int)line.Id,
                Packs = packs,
                Qty = qty,
                Reason = reason,
                User = user,
                RowVersion = line.RowVersion
            }, companyId);
            return BusinessOperationResult.Success();
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("The stock line", StringComparison.Ordinal))
        {
            return BusinessOperationResult.Failure(ex.Message);
        }
    }
}
