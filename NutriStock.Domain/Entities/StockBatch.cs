namespace NutriStock.Domain.Entities;

public class StockBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid ShelfId { get; set; }
    public Shelf Shelf { get; set; } = null!;

    public decimal Quantity { get; set; }
    public DateTime ExpirationDate { get; set; }
    public DateTime ReceivedDate { get; set; } = DateTime.UtcNow;

    // ─── Faz 4C (GS1-128): parti/lot izlenebilirliği ───
    // GS1 Application Identifier (10) tek barkod okutmasıyla gelir. Geri
    // çağırma (recall) ve FEFO için partiyi kalıcı saklarız. Nullable —
    // elle giriş yapan / lot'suz ürünler ve eski kayıtlar için boş kalır.
    public string? LotNumber { get; set; }

    // ─── Sprint 5A addition ───
    // Per-unit acquisition cost (TRY) at the moment this batch was received.
    // Distinct from Product.UnitPrice — that field is "current value", while
    // PurchasePrice is "what we actually paid". Z-Report needs both:
    //   "Ne aldık?"  → Σ(batch.Quantity * batch.PurchasePrice) for batches in period
    //   "Ne durumdayız?" → Σ(batch.Quantity * product.UnitPrice) current snapshot
    // Defaults to 0 so legacy rows (pre-migration) stay valid.
    public decimal PurchasePrice { get; set; }
}
