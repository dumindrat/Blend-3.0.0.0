namespace Blend.DataService.Reports.Blend;

public sealed class BlendSheetRecord
{
    public long Id { get; set; }
    public string? ItemName { get; set; }
    public int ItemType { get; set; }
    public string? LotNo { get; set; }
    public string? Invoice { get; set; }
    public string? BrokerCode { get; set; }
    public string? GardenMark { get; set; }
    public string? SaleDate { get; set; }
    public string? SaleCode { get; set; }
    public string? SaleType { get; set; }
    public string? Grade { get; set; }
    public string? Standard { get; set; }
    public string? TeaCertificates { get; set; }
    public decimal Packs { get; set; }
    public decimal NetWeight { get; set; }
    public decimal Qty { get; set; }
    public decimal Rate { get; set; }
    public decimal Value { get; set; }
    public string? TinNo { get; set; }
}

public sealed class BlendSheetParamRecord
{
    public string? ContractName { get; set; }
    public string? StandardName { get; set; }
    public string? BlendNo { get; set; }
    public string? DateOfCompletion { get; set; }
    public decimal? ClosedRate { get; set; }
    public decimal? ExportQty { get; set; }
    public decimal? BB { get; set; }
    public decimal? BG { get; set; }
    public decimal? STDBG { get; set; }
    public decimal? BL { get; set; }
    public bool IsClosed { get; set; }
    public bool IsConverted { get; set; }
    public string? TrialVersion { get; set; }
}

public sealed class BlendCanisterRecord
{
    public string? BlendNo { get; set; }
    public string? StockType { get; set; }
    public string? Standard { get; set; }
    public string? StockQty { get; set; }
    public string? Rate { get; set; }
}
