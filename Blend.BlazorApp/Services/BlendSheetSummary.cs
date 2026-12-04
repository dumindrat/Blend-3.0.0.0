using Blend.BusinessService.Reports.Blend;

namespace Blend.BlazorApp.Services;

// The Excel export follows the legacy POST calculations.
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

public sealed record LegacyBlendSheetPdfSummary(
    decimal LineQty, decimal LineValue, decimal BalanceQty, decimal BalanceValue,
    decimal BlendBalance, decimal? AveragePrice, decimal? Gain, decimal? Loss,
    decimal TotalPacks, decimal TotalNetWeight, decimal? PackingAverage)
{
    public static LegacyBlendSheetPdfSummary Create(BlendSheetParam header, IReadOnlyList<BlendSheet> rows)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(rows);
        var lines = rows.Where(row => row.ItemType == 1).ToArray();
        var balances = rows.Where(row => row.ItemType == 2).ToArray();
        var lineQty = lines.Sum(row => row.Qty);
        var balanceQty = balances.Sum(row => row.Qty);
        var packingRows = lines.Concat(balances).ToArray();
        var totalPacks = packingRows.Sum(row => row.Packs);
        var totalNetWeight = packingRows.Sum(row => row.NetWeight);
        return new(lineQty, lines.Sum(row => row.Value), balanceQty, balances.Sum(row => row.Value),
            header.BB ?? lineQty + balanceQty - (header.ExportQty ?? 0m), header.ClosedRate, header.BG, header.BL,
            totalPacks, totalNetWeight, totalPacks == 0 ? null : totalNetWeight / totalPacks);
    }
}
