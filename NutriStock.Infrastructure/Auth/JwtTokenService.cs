using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Infrastructure.Auth;

/// <summary>
/// Sprint 5D — issues HS256-signed JWT bearer tokens.
/// Faz 0 — access tokens are now short-lived; long-lived sessions ride on
/// opaque refresh tokens generated and hashed here.
///
/// Config (appsettings.Local.json -> Jwt):
///   Issuer / Audience     — token claims and validation values
///   Key                   — symmetric signing key (>= 32 chars, NOT in git)
///   AccessTokenMinutes    — access JWT lifetime (default 60)
///   RefreshTokenDays      — refresh token lifetime (default 30); this is
///                           what "Beni hatırla" actually lasts
/// </summary>
public class JwtTokenService : IJwtTokenService
{
    private readonly IConfiguration _config;

    public JwtTokenService(IConfiguration config)
    {
        _config = config;
    }

    public TimeSpan RefreshTokenLifetime =>
        TimeSpan.FromDays(int.TryParse(_config["Jwt:RefreshTokenDays"], out var d) ? d : 30);

    public (string Token, DateTime ExpiresAt) IssueToken(User user)
    {
        var issuer = _config["Jwt:Issuer"] ?? "NutriStock";
        var audience = _config["Jwt:Audience"] ?? "NutriStockMobile";
        var key = _config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("Jwt:Key missing from configuration (appsettings.Local.json).");

        var accessMinutes = int.TryParse(_config["Jwt:AccessTokenMinutes"], out var m) ? m : 60;
        var expiresAt = DateTime.UtcNow.AddMinutes(accessMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.Username),
            new("fullname", user.FullName ?? string.Empty),
            new(ClaimTypes.Role, user.Role ?? "Staff"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        var serialized = new JwtSecurityTokenHandler().WriteToken(token);
        return (serialized, expiresAt);
    }

    public string CreateRefreshTokenValue()
    {
        // 64 random bytes → Base64Url (no '+', '/', '=' — safe in JSON and URLs).
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public string HashRefreshToken(string refreshTokenValue)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(refreshTokenValue));
        return Convert.ToBase64String(hash);
    }
}
