using NutriStock.Domain.Enums;

namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — header of a business paper that justifies one or more
// stock movements (an irsaliye, a satış belgesi, an iade, an adjustment).
//
// One Document has many DocumentLines (the rows / "kalemler"). The
// command handler that creates a Document is also responsible for
// translating each line into the relevant StockBatch +/- and Transaction
// rows, so the rest of the system (Z-Report, recommendations, Inventory)
// keeps working without knowing Documents exist.
// ─────────────────────────────────────────────────────────────────
public class Document
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DocumentType DocumentType { get; set; } = DocumentType.PurchaseIn;

    // Free-text identifier the user types in: irsaliye number from the
    // supplier ("1662"), invoice number, internal sequence — whatever
    // they need to refer back to. Indexed for /documents?search=1662.
    public string DocumentNo { get; set; } = string.Empty;

    public Guid? PartyId { get; set; }
    public Party? Party { get; set; }

    public DateTime DocumentDate { get; set; } = DateTime.UtcNow;

    // Header-level totals snapshotted at creation. Stored as decimal so
    // we never lose accuracy on the financial side. Recomputed by the
    // command handler from the lines, then frozen — editing a line
    // requires re-creating the document so audit trail stays intact.
    public decimal TotalQuantity { get; set; }
    public decimal TotalAmount   { get; set; }

    public string? Notes { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<DocumentLine> Lines { get; set; } = new List<DocumentLine>();
}
