using System;

namespace NutriStock.Domain.Entities;

// ─── Faz 4E: Open API — dış sistem entegrasyonu ───
// Dış sistemler (Trendyol / Shopify / ERP) JWT yerine bir API anahtarıyla
// kimlik doğrular: HTTP başlığı  X-Api-Key: nsk_<prefix>.<secret>
// Ham anahtar YALNIZ oluşturulurken bir kez gösterilir; DB'de sadece
// SHA-256 özeti saklanır (parola gibi). Prefix, listede anahtarı tanımak
// ve gelen isteği hızlı eşlemek için açık saklanır.
public class ApiKey
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // İnsan-okur ad: "Trendyol Entegrasyonu", "Depo Robotu" ...
    public string Name { get; set; } = string.Empty;

    // Anahtarın açık öneki (ör. "nsk_a1b2c3d4") — gizli değil, eşleme için.
    public string Prefix { get; set; } = string.Empty;

    // Gizli kısmın SHA-256 özeti (Base64). Ham gizli asla saklanmaz.
    public string SecretHash { get; set; } = string.Empty;

    // Yetki kapsamı: "read" (yalnız GET) veya "write" (stok girişi/ayar da).
    public string Scope { get; set; } = "read";

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastUsedAtUtc { get; set; }

    // Anahtarı üreten yönetici (denetim için).
    public string? CreatedBy { get; set; }
}
