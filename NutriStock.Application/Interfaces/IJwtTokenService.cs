using NutriStock.Domain.Entities;

namespace NutriStock.Application.Interfaces;

/// <summary>
/// Sprint 5D — abstracts the JWT-bearer signing so the Application layer can
/// emit tokens without taking a runtime dependency on System.IdentityModel.
/// The concrete implementation lives in NutriStock.Infrastructure.
///
/// Faz 0 — split into a short-lived access token plus an opaque refresh
/// token. The refresh value is random (not a JWT); only its SHA-256 hash is
/// persisted, and CreateRefreshTokenValue/HashRefreshToken live here so every
/// handler hashes the same way.
/// </summary>
public interface IJwtTokenService
{
    /// <summary>
    /// Issue a signed short-lived access JWT for the supplied user. Includes
    /// sub (user id), name (username), fullname, and role claims.
    /// </summary>
    (string Token, DateTime ExpiresAt) IssueToken(User user);

    /// <summary>Cryptographically random opaque refresh token (Base64Url, 64 bytes).</summary>
    string CreateRefreshTokenValue();

    /// <summary>SHA-256 → Base64. Applied before any storage or lookup.</summary>
    string HashRefreshToken(string refreshTokenValue);

    /// <summary>Configured refresh token lifetime (Jwt:RefreshTokenDays, default 30).</summary>
    TimeSpan RefreshTokenLifetime { get; }
}
