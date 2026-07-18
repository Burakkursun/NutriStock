namespace NutriStock.Domain.Enums;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — kind of business paper backing a stock movement.
//
//   PurchaseIn — "İrsaliye Giriş": goods coming in from a supplier.
//                Stock increases. PartyId points to a Supplier.
//   Sale       — "Stok Çıkış / Satış": goods going out to a customer.
//                Stock decreases. PartyId points to a Customer (optional —
//                kitchen-floor consumption may have no party).
//   Return     — "İade": items coming back into the warehouse, either from
//                a customer (Sale return) or back to a supplier
//                (Purchase return). The accompanying lines decide whether
//                stock goes up or down; we keep a single Return type for
//                simplicity and use Notes to disambiguate.
//   Adjustment — manual stocktake correction document, used when the
//                physical count differs from the book quantity.
// ─────────────────────────────────────────────────────────────────
public enum DocumentType
{
    PurchaseIn = 0,
    Sale       = 1,
    Return     = 2,
    Adjustment = 3
}
