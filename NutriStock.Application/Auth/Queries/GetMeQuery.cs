using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Auth.Queries;

/// <summary>
/// Sprint 5D — returns the active user behind a given Id. Used by the mobile
/// "Beni hatırla" startup check: if AsyncStorage has a token, the app calls
/// /api/Auth/me; if it returns 200 the user is logged in, otherwise the token
/// is stale and the LoginScreen comes up.
/// </summary>
public record GetMeQuery(Guid UserId) : IRequest<UserSummaryDto?>;

public class GetMeQueryHandler : IRequestHandler<GetMeQuery, UserSummaryDto?>
{
    private readonly IApplicationDbContext _db;

    public GetMeQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<UserSummaryDto?> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.UserId && u.IsActive, cancellationToken);

        if (user == null) return null;

        return new UserSummaryDto
        {
            Id = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            Role = user.Role,
            MustChangePassword = user.MustChangePassword
        };
    }
}
