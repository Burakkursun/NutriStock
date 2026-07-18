using System;

namespace NutriStock.Domain.Entities;

// ─── Faz 4E: Webhook — olay bildirimi (push) ───
// Bir dış sistem stok olaylarına abone olur; olay gerçekleşince NutriStock
// abone URL'sine HMAC-SHA256 imzalı bir POST gönderir. İmza,  X-NutriStock-
// Signature  başlığında  sha256=<hex>  biçiminde taşınır; alıcı gövdeyi
// paylaşılan Secret ile doğrulayarak sahteciliği eler.
public class WebhookSubscription
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // İnsan-okur ad.
    public string Name { get; set; } = string.Empty;

    // Bildirim gönderilecek HTTPS uç noktası.
    public string Url { get; set; } = string.Empty;

    // Abone olunan olaylar — virgülle ayrık: "stock.added,stock.low,product.deleted".
    // "*" tüm olaylar demektir.
    public string Events { get; set; } = "*";

    // İmza için paylaşılan gizli (alıcıyla paylaşılır, DB'de açık tutulur —
    // özet değil, çünkü imzayı üretmek için ham değere ihtiyaç var).
    public string Secret { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Son teslim denemesi durumu (gözlemlenebilirlik).
    public DateTime? LastDeliveryAtUtc { get; set; }
    public int? LastStatusCode { get; set; }
    public int FailureCount { get; set; }
    public string? CreatedBy { get; set; }
}
