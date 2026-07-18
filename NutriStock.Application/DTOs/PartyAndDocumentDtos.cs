namespace NutriStock.Application.DTOs;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — wire DTOs for Party + Document + DocumentLine.
//
// Kept in a single file because the three classes only make sense
// together and grow at the same pace.
// ─────────────────────────────────────────────────────────────────

public class PartyDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PartyType { get; set; } = "Supplier"; // enum as string
    public string? TaxNo { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DocumentLineDto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? Sku { get; set; }
    public string? Barcode { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public string? Note { get; set; }
}

public class DocumentDto
{
    public Guid Id { get; set; }
    public string DocumentType { get; set; } = "PurchaseIn"; // enum as string
    public string DocumentNo { get; set; } = string.Empty;
    public Guid? PartyId { get; set; }
    public string? PartyName { get; set; }
    public DateTime DocumentDate { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public int LineCount { get; set; }
    public List<DocumentLineDto> Lines { get; set; } = new();
}

// ─── Input DTOs for the create endpoints ───
public class CreateDocumentLineInput
{
    /// <summary>
    /// Either ProductId (preferred) or one of Sku/Barcode must be set so
    /// the handler can resolve the product. ProductId wins if both are
    /// supplied.
    /// </summary>
    public Guid? ProductId { get; set; }
    public string? Sku      { get; set; }
    public string? Barcode  { get; set; }

    public decimal Quantity  { get; set; }
    public decimal UnitPrice { get; set; }
    public string? Note      { get; set; }

    // Sprint 11 — issue tracking per line (mirrors UpdateStockQuantityCommand)
    public string? Recipient       { get; set; }
    public string? Requester       { get; set; }
    public string? DestinationZone { get; set; }
}
