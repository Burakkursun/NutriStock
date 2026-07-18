using NutriStock.Domain.Enums;

namespace NutriStock.Domain.Entities;

public class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid StaffId { get; set; }
    public Staff Staff { get; set; } = null!;

    public decimal Quantity { get; set; }
    public TransactionType TransactionType { get; set; }
    public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

    // ─── Sprint 5A addition ───
    // Per-unit price at the moment the transaction was recorded.
    //   • For IN  rows  → equals the batch's PurchasePrice.
    //   • For OUT rows → equals the PurchasePrice of the FIFO batch that was
    //                    consumed (or Product.UnitPrice as a fallback when the
    //                    batch row no longer exists).
    // Snapshotting here makes monthly reports stable: if you change a
    // product's price next week, last month's consumption value doesn't change.
    public decimal UnitPriceAtTransaction { get; set; }

    // ─── Sprint 6 addition ───
    // Why was this transaction made? Drives report categorisation and lets
    // the UI render colour-coded chips (Sale / Return / Waste / Transfer …).
    // Defaults to Sale for OUT and Initial for IN when the caller does not
    // specify one.
    public TransactionReason Reason { get; set; } = TransactionReason.Sale;

    // Optional human-readable note attached to the movement (e.g. "Şantiye A'ya
    // gönderildi", "Sayım eksik çıktı", "Hasarlı palet"). Free text, no length
    // cap at the model level; the DB column is constrained to 500 chars below
    // in the EF configuration.
    public string? Note { get; set; }

    // ─── Sprint 11 — issue tracking (Stok Çıkış kim/nereye/kim için) ───
    // These map 1:1 to the columns the mekanik firm tracks on their
    // "Stok Çıkış" Excel sheet (Alan kişi / İsteyen formen / Kullanılan
    // Bölge). Optional, captured per-Transaction so partial FIFO consumption
    // across multiple batches still preserves the same destination info on
    // every resulting OUT row.

    /// <summary>Kim teslim aldı (e.g. "MAHMUT TAÇ"). Excel: "Alan kişi".</summary>
    public string? Recipient { get; set; }

    /// <summary>Kim talep etti (e.g. "BİROL"). Excel: "İsteyen formen".</summary>
    public string? Requester { get; set; }

    /// <summary>Nereye gitti (e.g. "BODRUM", "KOĞUŞLAR"). Excel: "Kullanılan Bölge".</summary>
    public string? DestinationZone { get; set; }

    // ─── Faz 0 — gerçek denetim izi ───
    // Which login account performed this movement. Stamped automatically in
    // ApplicationDbContext.SaveChangesAsync from the current JWT, so no
    // handler can forget it. Nullable: system jobs and pre-Faz0 rows have none.
    public Guid? UserId { get; set; }
    public User? User { get; set; }
}
