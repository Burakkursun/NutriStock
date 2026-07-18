namespace NutriStock.Domain.Enums;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — who is the counterparty on a Document?
//   Supplier — a vendor we buy from (e.g. BORSEL BORU)
//   Customer — a buyer we sell / ship to
//   Both     — a company we both buy from and sell to (rare but common
//              in trading houses; we keep them in one record instead
//              of duplicating contact info)
// ─────────────────────────────────────────────────────────────────
public enum PartyType
{
    Supplier = 0,
    Customer = 1,
    Both     = 2
}
