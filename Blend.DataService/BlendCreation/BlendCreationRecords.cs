using System;

namespace Blend.DataService.BlendCreation;

public sealed class BlendRecord
{
    public int Id { get; set; }
    public string? BlendNo { get; set; }
    public int Contract { get; set; }
    public string? ContractName { get; set; }
    public int Standard { get; set; }
    public string? StandardName { get; set; }
    public string? DateOfCompletion { get; set; }
    public decimal ExportQty { get; set; }
    public decimal LineQty { get; set; }
    public bool IsClosed { get; set; }
    public bool IsTeaBoardEnabled { get; set; }
    public string? CloseStatus { get; set; }
    public string? CreateDate { get; set; }
    public string? CreateUser { get; set; }
    public string? ModifiedDate { get; set; }
    public string? ModifiedUser { get; set; }
    public int CompanyId { get; set; }
    public bool IsAutoDocNo { get; set; }
    public string? User { get; set; }
}

public sealed class BlendDetailRecord
{
    public long BlendDetailId { get; set; }
    public long Id { get; set; }
    public long StockItemId { get; set; }
    public string? ItemType { get; set; }
    public string? BoxNo { get; set; }
    public string? LotNo { get; set; }
    public string? Invoice { get; set; }
    public string? Grade { get; set; }
    public string? Standard { get; set; }
    public string? SaleDate { get; set; }
    public string? SaleType { get; set; }
    public string? SaleCode { get; set; }
    public string? GardenMark { get; set; }
    public decimal NetWeight { get; set; }
    public decimal Packs { get; set; }
    public decimal Qty { get; set; }
    public decimal Rate { get; set; }
    public decimal Value { get; set; }
    public byte[]? RowVersion { get; set; }
}

public sealed class BlendItemRecord
{
    public long BlendDetailId { get; set; }
    public long BlendId { get; set; }
    public long StockId { get; set; }
    public long StockItemId { get; set; }
    public string? ItemName { get; set; }
    public decimal Packs { get; set; }
    public decimal BlendQty { get; set; }
    public string? User { get; set; }
    public byte[]? RowVersion { get; set; }
}

public sealed class StraightLineStockRecord
{
    public long Id { get; set; }
    public long StockItemId { get; set; }
    public string? BoxNo { get; set; }
    public int? SaleId { get; set; }
    public string? SaleCode { get; set; }
    public string? SaleDate { get; set; }
    public string? Invoice { get; set; }
    public string? LotNo { get; set; }
    public string? SaleType { get; set; }
    public string? BrokerCode { get; set; }
    public string? Grade { get; set; }
    public string? Standard { get; set; }
    public string? GardenMark { get; set; }
    public decimal NetWeight { get; set; }
    public decimal Packs { get; set; }
    public decimal? Qty { get; set; }
    public decimal? ReducedQty { get; set; }
    public decimal? Rate { get; set; }
    public decimal? Value { get; set; }
    public decimal ADPacks { get; set; }
    public decimal ADQty { get; set; }
    public bool IsRepeated { get; set; }
    public byte[]? RowVersion { get; set; }
    public string? ModifiedDate { get; set; }
}

public sealed class BlendStockRecord
{
    public long Id { get; set; }
    public long StockItemId { get; set; }
    public string? ItemName { get; set; }
    public string? StockName { get; set; }
    public string? ItemType { get; set; }
    public decimal Packs { get; set; }
    public decimal Qty { get; set; }
    public decimal Rate { get; set; }
    public decimal Value { get; set; }
    public int IsClosed { get; set; }
    public string? Status { get; set; }
    public byte[]? RowVersion { get; set; }
}

public sealed class BlendHeaderRecord
{
    public string? BlendNo { get; set; }
    public decimal ExportQty { get; set; }
}

public sealed class BlendExportStraightLineRecord
{
    public string? SaleDate { get; set; }
    public string? SaleCode { get; set; }
    public string? BrokerCode { get; set; }
    public string? LotNo { get; set; }
    public string? Invoice { get; set; }
    public string? GardenMark { get; set; }
    public string? Grade { get; set; }
    public string? Rate { get; set; }
    public string? Qty { get; set; }
    public string? Value { get; set; }
}

public sealed class BlendExportBalanceRecord
{
    public string? ClosedDate { get; set; }
    public string? BlendNo { get; set; }
    public string? BB { get; set; }
    public string? BG { get; set; }
    public string? ClosedRate { get; set; }
}

public sealed class BlendCloseSummaryRecord
{
    public decimal? ExportQty { get; set; }
    public decimal? LineQty { get; set; }
    public decimal? Rate { get; set; }
    public bool? IsClosed { get; set; }
    public decimal? ClosedRate { get; set; }
    public decimal? STDBB { get; set; }
    public decimal? STDBG { get; set; }
    public decimal? SiftedQty { get; set; }
    public decimal? BL { get; set; }
    public string? CloseDate { get; set; }
    public bool? IsCancelRequest { get; set; }
    public bool? IsShipment { get; set; }
    public bool? IsConverted { get; set; }
    public bool? IsPackGoodsCreate { get; set; }
    public string? PackGoodsCreateDate { get; set; }
}

public sealed class BlendAllocationRecord
{
    public string? BlendNo { get; set; }
    public decimal Qty { get; set; }
    public decimal Packs { get; set; }
    public string? CreateDate { get; set; }
}

public sealed class BlendQuickSearchRecord
{
    public string? ItemName { get; set; }
}
