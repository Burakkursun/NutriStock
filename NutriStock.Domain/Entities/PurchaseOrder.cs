using NutriStock.Domain.Enums;

namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Faz 3A — Satın Alma Siparişi (Purchase Order).
//
// Belge (Document) ile karıştırılmamalı: Document GEÇMİŞ bir hareketi
// kaydeder (mal zaten girdi/çıktı). PurchaseOrder ise GELECEK bir niyeti
// temsil eder — "şu tedarikçiden şunları alacağız". Mal geldikçe (mal kabul)
// PO satırlarının ReceivedQuantity'si artar ve o an gerçek StockBatch +
// Transaction yazılır. Yani PO stoğu doğrudan değiştirmez; MAL KABUL değiştirir.
// ─────────────────────────────────────────────────────────────────
public class PurchaseOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>İnsan-okur sipariş no ("SAS-20260711-0001"). Boşsa otomatik üretilir.</summary>
    public string OrderNo { get; set; } = string.Empty;

    public Guid? PartyId { get; set; }
    public Party? Party { get; set; }

    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;

    public DateTime OrderDate { get; set; } = DateTime.UtcNow;

    /// <summary>Beklenen teslim tarihi (opsiyonel).</summary>
    public DateTime? ExpectedDate { get; set; }

    /// <summary>Sipariş edilen kalemlerin toplam tutarı (miktar × birim fiyat).</summary>
    public decimal TotalAmount { get; set; }

    public string? Notes { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<PurchaseOrderLine> Lines { get; set; } = new List<PurchaseOrderLine>();
}

public class PurchaseOrderLine
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>Sipariş edilen miktar.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Şimdiye dek teslim alınan miktar (mal kabullerle artar).</summary>
    public decimal ReceivedQuantity { get; set; }

    /// <summary>Anlaşılan birim alış fiyatı; mal kabulde batch PurchasePrice'ına yazılır.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Bu satır için hedef raf kodu (mal kabulde kullanılır). Boşsa "Genel".</summary>
    public string? ShelfCode { get; set; }

    public string? Note { get; set; }

    /// <summary>Not-mapped: kalan (sipariş - teslim). Negatif olamaz.</summary>
    public decimal Remaining => Quantity - ReceivedQuantity > 0 ? Quantity - ReceivedQuantity : 0;
}
