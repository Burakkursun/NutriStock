using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Auth.Commands;

/// <summary>
/// Faz 0 — revoke the device's refresh token on logout, so "log out" means
/// the session actually dies server-side instead of only wiping AsyncStorage.
/// Idempotent: unknown or already-revoked tokens are treated as success —
/// the client is logging out either way.
/// </summary>
public class LogoutCommand : IRequest<bool>
{
    public string RefreshToken { get; set; } = string.Empty;
}

public class LogoutCommandHandler : IRequestHandler<LogoutCommand, bool>
{
    private readonly IApplicationDbContext _db;
    private readonly IJwtTokenService _jwt;

    public LogoutCommandHandler(IApplicationDbContext db, IJwtTokenService jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    public async Task<bool> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return true;

        var hash = _jwt.HashRefreshToken(request.RefreshToken.Trim());
        var row = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);

        if (row != null && row.RevokedAtUtc == null)
        {
            row.RevokedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return true;
    }
}
