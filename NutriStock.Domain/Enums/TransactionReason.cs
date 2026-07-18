namespace NutriStock.Domain.Enums;

// ─────────────────────────────────────────────────────────────────
// Sprint 6 — why was this transaction made?
//
// Captured on every stock movement (IN or OUT) so that reports can split
// consumption between "actual sales" and "wastage / corrections", and the
// monthly Z-Report can be reconciled against business reality.
//
//   Sale         — normal customer / project consumption (default for OUT)
//   Return       — customer returned the item (becomes IN row)
//   Waste        — expired / damaged stock removed from inventory
//   Transfer     — moved to another shelf or warehouse (no value change)
//   CountAdjust  — physical stocktake correction (count differed from books)
//   Initial      — initial seed load (used by Add Stock first time)
//   Other        — free-text note explains it
// ─────────────────────────────────────────────────────────────────
public enum TransactionReason
{
    Sale = 0,
    Return = 1,
    Waste = 2,
    Transfer = 3,
    CountAdjust = 4,
    Initial = 5,
    Other = 99
}
