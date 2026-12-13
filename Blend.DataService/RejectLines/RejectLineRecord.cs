namespace Blend.DataService.RejectLines;

public sealed class RejectLineRecord
{
    public int PurchaseId { get; set; }
    public int StockId { get; set; }
    public decimal Packs { get; set; }
    public decimal Qty { get; set; }
    public string? Reason { get; set; }
    public string? User { get; set; }
    public byte[]? RowVersion { get; set; }
}
