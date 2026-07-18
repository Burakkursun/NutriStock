using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Audit;

/// <summary>
/// Faz 1 (Sprint 1D) — denetim izi listesi (yalnız Admin controller'dan gelir).
/// Filtreler: serbest arama (kullanıcı adı / işlem / detay), işlem türü,
/// yalnız-başarısızlar, tarih aralığı. Her zaman en yeni üstte.
/// </summary>
public record GetAuditLogsQuery(
    string? Search,
    string? Action,
    bool FailedOnly,
    DateTime? From,
    DateTime? To,
    int Page,
    int PageSize
) : IRequest<PagedResult<AuditLogDto>>;

public class AuditLogDto
{
    public Guid Id { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UserId { get; set; }
    public string? Username { get; set; }
    public string? IpAddress { get; set; }
    public string Action { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Detail { get; set; }
}

public class GetAuditLogsQueryHandler : IRequestHandler<GetAuditLogsQuery, PagedResult<AuditLogDto>>
{
    private const int MaxPageSize = 100;

    private readonly IApplicationDbContext _db;

    public GetAuditLogsQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResult<AuditLogDto>> Handle(GetAuditLogsQuery request, CancellationToken ct)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize <= 0 ? 30 : Math.Min(request.PageSize, MaxPageSize);

        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.Trim().ToLowerInvariant();
            query = query.Where(a =>
                (a.Username != null && a.Username.ToLower().Contains(s)) ||
                a.Action.ToLower().Contains(s) ||
                (a.Detail != null && a.Detail.ToLower().Contains(s)) ||
                (a.IpAddress != null && a.IpAddress.Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(request.Action))
            query = query.Where(a => a.Action == request.Action.Trim());

        if (request.FailedOnly)
            query = query.Where(a => !a.Success);

        if (request.From.HasValue)
            query = query.Where(a => a.CreatedAtUtc >= request.From.Value);
        if (request.To.HasValue)
            query = query.Where(a => a.CreatedAtUtc < request.To.Value);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                CreatedAtUtc = a.CreatedAtUtc,
                UserId = a.UserId,
                Username = a.Username,
                IpAddress = a.IpAddress,
                Action = a.Action,
                Success = a.Success,
                Detail = a.Detail
            })
            .ToListAsync(ct);

        return PagedResult<AuditLogDto>.Create(items, total, page, pageSize);
    }
}

/// <summary>Filtre çipleri için: logda geçen farklı işlem adları.</summary>
public record GetAuditActionsQuery : IRequest<List<string>>;

public class GetAuditActionsQueryHandler : IRequestHandler<GetAuditActionsQuery, List<string>>
{
    private readonly IApplicationDbContext _db;
    public GetAuditActionsQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<List<string>> Handle(GetAuditActionsQuery request, CancellationToken ct)
    {
        return await _db.AuditLogs
            .AsNoTracking()
            .Select(a => a.Action)
            .Distinct()
            .OrderBy(a => a)
            .ToListAsync(ct);
    }
}
