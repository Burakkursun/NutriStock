using NutriStock.Domain.Enums;

namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Faz 3B — Fiziksel Sayım Oturumu.
//
// Tek seferlik "hepsini say + Adjustment belgesi" yerine KALICI oturum:
// operatör(ler) zaman içinde kalem ekler (barkod okutup miktar girer),
// her kalem o anki sistem miktarını (kitap) anlık kaydeder. Oturum
// "Onayla" ile kapanınca, sayılan ≠ kitap olan her ürün için CountAdjust
// stok düzeltmesi uygulanır. Onaya kadar STOK DEĞİŞMEZ.
// ─────────────────────────────────────────────────────────────────
public class StocktakeSession
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>İnsan-okur oturum no ("SAY-20260711-0001"). Boşsa otomatik.</summary>
    public string SessionNo { get; set; } = string.Empty;

    public StocktakeStatus Status { get; set; } = StocktakeStatus.Open;

    /// <summary>Opsiyonel: sayım bu depoya kısıtlı (bilgi amaçlı; sayım ürün bazlı).</summary>
    public Guid? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }

    public string? Notes { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    public ICollection<StocktakeCount> Counts { get; set; } = new List<StocktakeCount>();
}

public class StocktakeCount
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid StocktakeSessionId { get; set; }
    public StocktakeSession Session { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>Sayımın girildiği andaki kitap (sistem) miktarı — anlık görüntü.</summary>
    public decimal SystemQuantityAtCount { get; set; }

    /// <summary>Fiziksel sayımda bulunan miktar.</summary>
    public decimal CountedQuantity { get; set; }

    public DateTime CountedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Not-mapped: fark = sayılan - kitap (onayda görüntü için).</summary>
    public decimal Variance => CountedQuantity - SystemQuantityAtCount;
}
