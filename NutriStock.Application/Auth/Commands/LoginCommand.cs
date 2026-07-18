using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.Auth.Commands;

/// <summary>
/// Sprint 5D — verify credentials and issue tokens.
/// Faz 0 additions:
///   • Brute-force lockout: 5 consecutive failures → 15 minutes locked.
///     Counter lives on the User row so it survives restarts and applies
///     across devices.
///   • Issues a rotating refresh token alongside the short-lived access JWT.
///   • Stamps LastLoginAtUtc for the admin user list.
///
/// Username lookup is case-insensitive. Failure returns Auth=null so the
/// controller can translate to 401 without leaking "user not found" vs
/// "wrong password".
/// </summary>
public class LoginCommand : IRequest<LoginOutcome>
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class LoginCommandHandler : IRequestHandler<LoginCommand, LoginOutcome>
{
    // 5 wrong passwords in a row lock the account for 15 minutes.
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

    private readonly IApplicationDbContext _db;
    private readonly IJwtTokenService _jwt;

    public LoginCommandHandler(IApplicationDbContext db, IJwtTokenService jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    public async Task<LoginOutcome> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var username = (request.Username ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(request.Password))
            return new LoginOutcome();

        var user = await _db.Users
            .FirstOrDefaultAsync(u =>
                u.Username.ToLower() == username.ToLower() && u.IsActive,
                cancellationToken);

        if (user == null) return new LoginOutcome();

        var now = DateTime.UtcNow;

        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > now)
            return new LoginOutcome { LockedUntilUtc = user.LockoutEndUtc };

        var valid = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
        if (!valid)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockoutEndUtc = now.Add(LockoutWindow);
                user.FailedLoginCount = 0;
            }
            await _db.SaveChangesAsync(cancellationToken);

            // Report the lock immediately on the attempt that triggered it.
            return user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > now
                ? new LoginOutcome { LockedUntilUtc = user.LockoutEndUtc }
                : new LoginOutcome();
        }

        // Success — clear failure state and record the login moment.
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginAtUtc = now;

        var (token, expiresAt) = _jwt.IssueToken(user);

        var refreshValue = _jwt.CreateRefreshTokenValue();
        var refreshRow = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = _jwt.HashRefreshToken(refreshValue),
            ExpiresAtUtc = now.Add(_jwt.RefreshTokenLifetime),
        };
        _db.RefreshTokens.Add(refreshRow);

        await _db.SaveChangesAsync(cancellationToken);

        return new LoginOutcome
        {
            Auth = new AuthResultDto
            {
                Token = token,
                ExpiresAt = expiresAt,
                RefreshToken = refreshValue,
                RefreshExpiresAt = refreshRow.ExpiresAtUtc,
                User = new UserSummaryDto
                {
                    Id = user.Id,
                    Username = user.Username,
                    FullName = user.FullName,
                    Role = user.Role,
                    MustChangePassword = user.MustChangePassword
                }
            }
        };
    }
}
