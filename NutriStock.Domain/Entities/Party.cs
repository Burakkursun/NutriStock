using NutriStock.Domain.Enums;

namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — counterparty on a Document.
//
// A single Party row backs every Supplier ("BORSEL BORU"), every Customer,
// and the rarer "Both" case where the company is on both sides of the
// ledger. By keeping all counterparties in one table we get a unified
// search ("complete BORSEL BORU's address, regardless of role") and a
// single relationship from Document.PartyId.
//
// All contact fields are nullable so the entry form stays short: the
// minimum to create a party is just Name + Type.
// ─────────────────────────────────────────────────────────────────
public class Party
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public PartyType PartyType { get; set; } = PartyType.Supplier;

    // Turkish "Vergi No" — 10-digit corporate tax id or 11-digit TCKN.
    public string? TaxNo { get; set; }

    public string? Phone   { get; set; }
    public string? Email   { get; set; }
    public string? Address { get; set; }
    public string? City    { get; set; }
    public string? Notes   { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
