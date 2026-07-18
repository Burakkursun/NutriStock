namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — one row on a document (kalem).
//
// Carries the Product reference + the per-unit price at the moment the
// document was created. This snapshot makes a closed irsaliye/iade
// audit-stable in exactly the same way Sprint 5A's
// UnitPriceAtTransaction does for individual Transactions.
// ─────────────────────────────────────────────────────────────────
public class DocumentLine
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public decimal Quantity { get; set; }

    /// <summary>Per-unit price snapshot (price the buyer is paying).</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Quantity * UnitPrice, persisted so reports don't need to recompute.</summary>
    public decimal LineTotal { get; set; }

    /// <summary>Optional per-line note (e.g. "kırık geldi, iade").</summary>
    public string? Note { get; set; }
}
