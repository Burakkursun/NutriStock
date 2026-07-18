namespace NutriStock.Domain.Enums;

// ─────────────────────────────────────────────────────────────────
// Sprint 19 — bir Payment kime/kimden?
//   Incoming = bir müşteri bize ödedi (alacağımız azaldı)
//   Outgoing = biz bir tedarikçiye ödedik (borcumuz azaldı)
// Yön, bakiye toplamasında işareti belirler.
// ─────────────────────────────────────────────────────────────────
public enum PaymentDirection
{
    Incoming = 0,
    Outgoing = 1
}
