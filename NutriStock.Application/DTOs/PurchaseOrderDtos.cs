namespace NutriStock.Application.DTOs;

public class PurchaseOrderLineDto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? Barcode { get; set; }
    public string? Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal Remaining { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public string? ShelfCode { get; set; }
    public string? Note { get; set; }
}

public class PurchaseOrderDto
{
    public Guid Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft";        // enum as string
    public Guid? PartyId { get; set; }
    public string? PartyName { get; set; }
    public DateTime OrderDate { get; set; }
    public DateTime? ExpectedDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public int LineCount { get; set; }
    /// <summary>Toplam sipariş miktarına göre teslim alınan yüzde (0-100).</summary>
    public int ReceivedPercent { get; set; }
    public List<PurchaseOrderLineDto> Lines { get; set; } = new();
}
