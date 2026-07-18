using NutriStock.Domain.Enums;

namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Sprint 19 — Party (Supplier / Customer) ödeme hareketi.
//
// Bakiye hesabı:
//   • Sale     belgesi → customer borçlanır (+)
//   • PurchaseIn       → biz tedarikçiye borçlanırız (-)
//   • Return belgesi   → tersi
//   • Payment Incoming → alacak azalır (-) — müşteri ödedi
//   • Payment Outgoing → borç azalır (+)  — biz ödedik
//
// Tek formül: balance = SUM(docs ± totalAmount) - SUM(payments ± amount)
// Konvansiyon: pozitif bakiye → bize borçlu, negatif → biz borçluyuz.
// ─────────────────────────────────────────────────────────────────
public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PartyId { get; set; }
    public Party Party { get; set; } = null!;

    public PaymentDirection Direction { get; set; } = PaymentDirection.Incoming;
    public PaymentMethod    Method    { get; set; } = PaymentMethod.Cash;

    public decimal Amount { get; set; }

    /// <summary>İşlem tarihi (banka dekontuna işlenen tarih vb).</summary>
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;

    public string? Reference { get; set; }   // dekont no / fiş no
    public string? Notes     { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
