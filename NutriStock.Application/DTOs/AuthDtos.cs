namespace NutriStock.Application.DTOs;

/// <summary>
/// Returned by POST /api/Auth/login, /refresh and /change-password.
/// Mobile stores Token + RefreshToken in AsyncStorage; when the short-lived
/// access token expires, the axios interceptor swaps RefreshToken for a new
/// pair transparently ("Beni hatırla" without a 30-day access token).
/// </summary>
public class AuthResultDto
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }

    // ─── Faz 0 ───
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime RefreshExpiresAt { get; set; }

    public UserSummaryDto User { get; set; } = new();
}

/// <summary>
/// Lightweight projection of User — never exposes PasswordHash.
/// </summary>
public class UserSummaryDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "Staff";

    /// <summary>Faz 0 — client must show the change-password screen first.</summary>
    public bool MustChangePassword { get; set; }
}

/// <summary>
/// Faz 0 — row on the admin user-management list. Superset of UserSummaryDto
/// with account state; still never exposes PasswordHash.
/// </summary>
public class UserAdminDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "Staff";
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}

/// <summary>
/// Faz 0 — outcome of a login attempt. Distinguishes "wrong credentials"
/// from "account temporarily locked" so the controller can return an
/// actionable message without leaking which usernames exist.
/// </summary>
public class LoginOutcome
{
    public AuthResultDto? Auth { get; set; }

    /// <summary>Non-null when the account is locked out.</summary>
    public DateTime? LockedUntilUtc { get; set; }

    public bool Success => Auth != null;
}
