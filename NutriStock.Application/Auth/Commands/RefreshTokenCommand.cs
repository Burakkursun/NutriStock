using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.Auth.Commands;

/// <summary>
/// Faz 0 — exchange a valid refresh token for a fresh (access, refresh) pair.
///
/// Rotation: the presented token is revoked and replaced in the same
/// transaction, so each refresh value works exactly once. A replayed old
/// token finds its row revoked and gets 401 — the client then falls back to
/// the login screen.
///
/// Returns null when the token is unknown, expired, revoked, or the user has
/// been deactivated in the meantime (deactivation therefore takes effect
/// within one access-token lifetime, not 30 days).
/// </summary>
public class RefreshTokenCommand : IRequest<AuthResultDto?>
{
    public string RefreshToken { get; set; } = string.Empty;
}

public class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, AuthResultDto?>
{
    private readonly IApplicationDbContext _db;
    private readonly IJwtTokenService _jwt;

    public RefreshTokenCommandHandler(IApplicationDbContext db, IJwtTokenService jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    public async Task<AuthResultDto?> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return null;

        var hash = _jwt.HashRefreshToken(request.RefreshToken.Trim());

        var row = await _db.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);

        if (row == null || !row.IsActive || row.User == null || !row.User.IsActive)
            return null;

        var now = DateTime.UtcNow;

        // Rotate: kill the presented token, mint its successor.
        row.RevokedAtUtc = now;

        var newValue = _jwt.CreateRefreshTokenValue();
        var newRow = new RefreshToken
        {
            UserId = row.UserId,
            TokenHash = _jwt.HashRefreshToken(newValue),
            ExpiresAtUtc = now.Add(_jwt.RefreshTokenLifetime),
        };
        _db.RefreshTokens.Add(newRow);

        var (token, expiresAt) = _jwt.IssueToken(row.User);

        await _db.SaveChangesAsync(cancellationToken);

        return new AuthResultDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            RefreshToken = newValue,
            RefreshExpiresAt = newRow.ExpiresAtUtc,
            User = new UserSummaryDto
            {
                Id = row.User.Id,
                Username = row.User.Username,
                FullName = row.User.FullName,
                Role = row.User.Role,
                MustChangePassword = row.User.MustChangePassword
            }
        };
    }
}
