namespace NutriStock.Domain.Entities;

/// <summary>
/// Faz 0 — one long-lived refresh credential per device/session.
///
/// The client never sends the access token here; it exchanges this token for
/// a fresh (access, refresh) pair via POST /api/Auth/refresh. We store only
/// a SHA-256 hash of the value — a database leak must not leak usable
/// credentials, same principle as password hashing.
///
/// Rotation: every successful refresh revokes this row and inserts a new one,
/// so a stolen-and-replayed old token dies on first legitimate use.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>SHA-256 (Base64) of the raw token. Raw value is never persisted.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Set on logout, rotation or admin revoke. Non-null ⇒ unusable.</summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>Not mapped (no setter): usable = not revoked and not expired.</summary>
    public bool IsActive => RevokedAtUtc == null && DateTime.UtcNow < ExpiresAtUtc;
}
