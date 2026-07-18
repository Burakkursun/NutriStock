using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Users;

/// <summary>
/// Faz 0 — admin user list. Newest first so a freshly created account is
/// immediately visible at the top of the management screen.
/// </summary>
public record GetUsersQuery : IRequest<List<UserAdminDto>>;

public class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, List<UserAdminDto>>
{
    private readonly IApplicationDbContext _db;

    public GetUsersQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<List<UserAdminDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        return await _db.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new UserAdminDto
            {
                Id = u.Id,
                Username = u.Username,
                FullName = u.FullName,
                Role = u.Role,
                IsActive = u.IsActive,
                MustChangePassword = u.MustChangePassword,
                CreatedAt = u.CreatedAt,
                LastLoginAtUtc = u.LastLoginAtUtc
            })
            .ToListAsync(cancellationToken);
    }
}
