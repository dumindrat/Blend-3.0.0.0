using Blend.BusinessService.Reports.Blend;

namespace Blend.BlazorApp.Services;

// Mirrors the legacy blend sheet figures: closed blends use the stored balance and canister rate.
public sealed record BlendSheetSummary(
    decimal LineQty, decimal LineValue, decimal BalanceQty, decimal BalanceValue,
    decimal BlendBalance, decimal AveragePrice, decimal Gain, decimal Loss)
{
    public static BlendSheetSummary Create(BlendSheetParam header, IReadOnlyList<BlendSheet> rows, decimal? closedRate)
    {
        var lines = rows.Where(row => row.ItemType == 1).ToArray();
        var balances = rows.Where(row => row.ItemType == 2).ToArray();
        var lineQty = lines.Sum(row => row.Qty);
        var lineValue = lines.Sum(row => row.Value);
        var balanceQty = balances.Sum(row => row.Qty);
        var balanceValue = balances.Sum(row => row.Value);
        var totalQty = lineQty + balanceQty;
        var blendBalance = header.IsClosed ? header.BB ?? 0m : totalQty - (header.ExportQty ?? 0m);
        var average = header.IsClosed ? closedRate ?? 0m : totalQty == 0 ? 0m : (lineValue + balanceValue) / totalQty;
        return new(lineQty, lineValue, balanceQty, balanceValue, blendBalance, average,
            header.IsClosed ? header.BG ?? 0m : 0m, header.IsClosed ? header.BL ?? 0m : 0m);
    }
}
