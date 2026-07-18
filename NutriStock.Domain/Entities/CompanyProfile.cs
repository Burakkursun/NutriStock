namespace NutriStock.Domain.Entities;

// ─────────────────────────────────────────────────────────────────
// Sprint 15 — single-row company profile.
//
// Intentionally a singleton table: the deployment serves one
// company. The onboarding screen creates the row on first launch
// and the Settings screen edits it. Industry drives small UI
// hints (default expiration window, label set), Currency drives
// number formatting.
// ─────────────────────────────────────────────────────────────────
public class CompanyProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name      { get; set; } = string.Empty;
    public string Industry  { get; set; } = "General"; // Mechanical / Food / Pharmacy / General
    public string? TaxNo    { get; set; }
    public string? Phone    { get; set; }
    public string? Email    { get; set; }
    public string? Address  { get; set; }
    public string  Currency { get; set; } = "TRY";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
