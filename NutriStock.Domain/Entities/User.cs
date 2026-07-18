namespace NutriStock.Domain.Entities;

/// <summary>
/// Sprint 5D — a login account. Separate from Staff (which exists for
/// audit-trail FK purposes and was getting auto-created as "System" before
/// user accounts existed). When a logged-in User performs an action we still
/// write the audit row against the System Staff for now; a future sprint can
/// link User ↔ Staff one-to-one to track "kim ekledi".
/// </summary>
public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Login name. Stored case-sensitively but matched ignore-case at login.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>BCrypt hash. Includes the salt — never store plaintext.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    /// <summary>"Admin" or "Staff". Stored as string for human-readability in DB tools.</summary>
    public string Role { get; set; } = "Staff";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ─── Faz 0: güvenlik sertleştirme ───

    /// <summary>Consecutive failed login attempts. Reset to 0 on success.</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>While UtcNow &lt; this, logins are rejected (brute-force lock).</summary>
    public DateTime? LockoutEndUtc { get; set; }

    /// <summary>
    /// True for seeded/reset accounts: the client must route the user to the
    /// change-password screen before letting them into the app.
    /// </summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Last successful login — surfaced on the admin user list.</summary>
    public DateTime? LastLoginAtUtc { get; set; }
}
