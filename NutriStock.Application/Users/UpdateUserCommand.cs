using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Users;

/// <summary>
/// Faz 0 — admin edits an account: full name, role, active flag.
///
/// Self-lockout guards (the classic ways an admin bricks the system):
///   • You cannot change your own role or deactivate yourself.
///   • You cannot demote or deactivate the LAST active admin.
/// Deactivating a user also revokes their refresh tokens, so the account is
/// out within one access-token lifetime, not at next login.
/// </summary>
public class UpdateUserCommand : IRequest<UpdateUserResult>
{
    /// <summary>Set by the controller from the JWT — the admin performing the edit.</summary>
    public Guid ActingUserId { get; set; }

    public Guid TargetUserId { get; set; }

    public string? FullName { get; set; }
    public string? Role { get; set; }       // "Admin" | "Staff"
    public bool? IsActive { get; set; }
}

public class UpdateUserResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, UpdateUserResult>
{
    private readonly IApplicationDbContext _db;

    public UpdateUserCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<UpdateUserResult> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == request.TargetUserId, cancellationToken);
        if (user == null)
            return Fail("Kullanıcı bulunamadı.");

        var isSelf = request.ActingUserId == request.TargetUserId;

        // ── Role change ──
        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            // Faz 1: dört rollü model — bilinmeyen rol reddedilir.
            var newRole = NutriStock.Domain.Enums.UserRoles.Normalize(request.Role);
            if (newRole == null)
                return Fail("Geçersiz rol. Geçerli değerler: Admin, Manager, Staff, Viewer.");

            if (newRole != user.Role)
            {
                if (isSelf)
                    return Fail("Kendi rolünüzü değiştiremezsiniz.");

                if (user.Role == "Admin" && newRole != "Admin" &&
                    !await AnotherActiveAdminExists(user.Id, cancellationToken))
                    return Fail("Sistemdeki son aktif admin düşürülemez.");

                user.Role = newRole;
            }
        }

        // ── Active flag ──
        if (request.IsActive.HasValue && request.IsActive.Value != user.IsActive)
        {
            if (!request.IsActive.Value)
            {
                if (isSelf)
                    return Fail("Kendi hesabınızı pasifleştiremezsiniz.");

                if (user.Role == "Admin" &&
                    !await AnotherActiveAdminExists(user.Id, cancellationToken))
                    return Fail("Sistemdeki son aktif admin pasifleştirilemez.");

                // Kill the deactivated user's sessions.
                var tokens = await _db.RefreshTokens
                    .Where(r => r.UserId == user.Id && r.RevokedAtUtc == null)
                    .ToListAsync(cancellationToken);
                foreach (var t in tokens)
                    t.RevokedAtUtc = DateTime.UtcNow;
            }

            user.IsActive = request.IsActive.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.FullName))
            user.FullName = request.FullName.Trim();

        await _db.SaveChangesAsync(cancellationToken);
        return new UpdateUserResult { Success = true, Message = "Kullanıcı güncellendi." };
    }

    private async Task<bool> AnotherActiveAdminExists(Guid excludingUserId, CancellationToken ct) =>
        await _db.Users.AnyAsync(
            u => u.Id != excludingUserId && u.Role == "Admin" && u.IsActive, ct);

    private static UpdateUserResult Fail(string message) =>
        new() { Success = false, Message = message };
}
