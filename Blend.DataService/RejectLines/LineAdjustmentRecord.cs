namespace Blend.DataService.RejectLines;

public sealed class LineAdjustmentRecord
{
    public int AdjustmentId { get; set; }
    public decimal Packs { get; set; }
    public decimal Qty { get; set; }
    public string? AdjustmentType { get; set; }
    public string? Reason { get; set; }
    public string? Status { get; set; }
    public int? StatusId { get; set; }
    public byte[]? RowVersion { get; set; }
    public string? User { get; set; }
}
