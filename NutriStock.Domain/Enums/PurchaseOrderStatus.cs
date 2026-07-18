namespace NutriStock.Domain.Enums;

/// <summary>
/// Faz 3A — satın alma siparişinin yaşam döngüsü.
///
///   Draft            — taslak; henüz tedarikçiye gönderilmedi, düzenlenebilir.
///   Sent             — tedarikçiye iletildi (PDF/e-posta); mal bekleniyor.
///   PartiallyReceived— kalemlerin bir kısmı teslim alındı, kalanı bekliyor.
///   Received         — tüm kalemler tam teslim alındı; sipariş kapandı.
///   Cancelled        — iptal edildi (teslim alınmış miktar varsa iptal edilemez).
///
/// int olarak saklanır — sıra asla değişmez, yeni durum sona eklenir.
/// </summary>
public enum PurchaseOrderStatus
{
    Draft = 0,
    Sent = 1,
    PartiallyReceived = 2,
    Received = 3,
    Cancelled = 4
}
