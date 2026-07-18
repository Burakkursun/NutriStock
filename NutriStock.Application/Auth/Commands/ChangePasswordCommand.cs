using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.Auth.Commands;

/// <summary>
/// Faz 0 — the logged-in user changes their own password.
///
/// Security posture: every refresh token of the user is revoked (any stolen
/// session on another device dies), then a brand-new pair is issued so the
/// device performing the change stays logged in. Clears MustChangePassword —
/// this is the endpoint the forced-change screen calls.
/// </summary>
public class ChangePasswordCommand : IRequest<ChangePasswordResult>
{
    /// <summary>Set by the controller from the JWT — never from the body.</summary>
    public Guid UserId { get; set; }

    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class ChangePasswordResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public AuthResultDto? Auth { get; set; }
}

public class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand, ChangePasswordResult>
{
    private const int MinPasswordLength = 8;

    private readonly IApplicationDbContext _db;
    private readonly IJwtTokenService _jwt;

    public ChangePasswordCommandHandler(IApplicationDbContext db, IJwtTokenService jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    public async Task<ChangePasswordResult> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var newPassword = request.NewPassword ?? string.Empty;

        if (newPassword.Length < MinPasswordLength)
            return Fail($"Yeni parola en az {MinPasswordLength} karakter olmalı.");
        if (!newPassword.Any(char.IsLetter) || !newPassword.Any(char.IsDigit))
            return Fail("Yeni parola en az bir harf ve bir rakam içermeli.");
        if (string.Equals(newPassword, request.CurrentPassword))
            return Fail("Yeni parola mevcut parolayla aynı olamaz.");

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == request.UserId && u.IsActive, cancellationToken);
        if (user == null)
            return Fail("Kullanıcı bulunamadı.");

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword ?? string.Empty, user.PasswordHash))
            return Fail("Mevcut parola hatalı.");

        var now = DateTime.UtcNow;

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        user.MustChangePassword = false;

        // Kill every existing session; the new pair below replaces this one.
        var activeTokens = await _db.RefreshTokens
            .Where(r => r.UserId == user.Id && r.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var t in activeTokens)
            t.RevokedAtUtc = now;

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

        return new ChangePasswordResult
        {
            Success = true,
            Message = "Parola güncellendi.",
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
                    MustChangePassword = false
                }
            }
        };
    }

    private static ChangePasswordResult Fail(string message) =>
        new() { Success = false, Message = message };
}
