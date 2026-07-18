namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Sprint 20 — Expo Push device token kaydı.
//
// Mobil uygulama login olduktan sonra cihazın Expo push token'ını
// alır ve buraya kaydeder. Backend, kritik stok / yakın SKT durumunda
// bu token'lara Expo Push API üzerinden bildirim gönderir.
//
// Aynı cihazın token'ı zaman zaman yenilenir; unique index Token
// üzerindedir, böylece duplicate yazma yerine update yapılır.
// ─────────────────────────────────────────────────────────────────
public class PushDeviceToken
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? UserId { get; set; }            // null = anonim kayıt (login öncesi seedlama)
    public string ExpoToken { get; set; } = string.Empty;
    public string? Platform { get; set; }        // "ios" | "android"
    public string? DeviceName { get; set; }      // "iPhone 14" gibi opsiyonel ipucu

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeen  { get; set; } = DateTime.UtcNow;
}
