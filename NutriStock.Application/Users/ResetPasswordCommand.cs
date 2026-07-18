using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Users;

/// <summary>
/// Faz 0 — admin sets a temporary password for a user ("parolamı unuttum"
/// flow without e-mail infrastructure: the admin tells the user the temp
/// password verbally, the user is forced to change it at first login via
/// MustChangePassword). All of the target's sessions are revoked.
/// </summary>
public class ResetPasswordCommand : IRequest<ResetPasswordResult>
{
    /// <summary>Set by the controller from the JWT.</summary>
    public Guid ActingUserId { get; set; }

    public Guid TargetUserId { get; set; }
    public string NewPassword { get; set; } = string.Empty;
}

public class ResetPasswordResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, ResetPasswordResult>
{
    private const int MinPasswordLength = 8;

    private readonly IApplicationDbContext _db;

    public ResetPasswordCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ResetPasswordResult> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var password = request.NewPassword ?? string.Empty;
        if (password.Length < MinPasswordLength)
            return Fail($"Geçici parola en az {MinPasswordLength} karakter olmalı.");

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == request.TargetUserId, cancellationToken);
        if (user == null)
            return Fail("Kullanıcı bulunamadı.");

        // Own password goes through /api/Auth/change-password (verifies the
        // current one); reset is for OTHER people's forgotten passwords.
        if (request.ActingUserId == request.TargetUserId)
            return Fail("Kendi parolanızı 'Parola Değiştir' ekranından güncelleyin.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        user.MustChangePassword = true;
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;

        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == user.Id && r.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var t in tokens)
            t.RevokedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return new ResetPasswordResult
        {
            Success = true,
            Message = "Geçici parola atandı. Kullanıcı ilk girişte parolasını değiştirecek."
        };
    }

    private static ResetPasswordResult Fail(string message) =>
        new() { Success = false, Message = message };
}
