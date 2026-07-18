using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Parties;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — Parties (Suppliers + Customers)
//
// CreatePartyCommand — new party with minimum data (Name + Type).
// GetPartiesQuery    — list + search + filter by PartyType, paged.
// ─────────────────────────────────────────────────────────────────

public class CreatePartyCommand : IRequest<PartyDto>
{
    public string Name { get; set; } = string.Empty;
    public string? PartyType { get; set; }  // "Supplier" | "Customer" | "Both"
    public string? TaxNo   { get; set; }
    public string? Phone   { get; set; }
    public string? Email   { get; set; }
    public string? Address { get; set; }
    public string? City    { get; set; }
    public string? Notes   { get; set; }
}

public class CreatePartyCommandHandler : IRequestHandler<CreatePartyCommand, PartyDto>
{
    private readonly IApplicationDbContext _db;
    public CreatePartyCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<PartyDto> Handle(CreatePartyCommand req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new ArgumentException("Party name is required.");

        var typed = PartyType.Supplier;
        if (!string.IsNullOrWhiteSpace(req.PartyType)
            && Enum.TryParse<PartyType>(req.PartyType, ignoreCase: true, out var parsed))
        {
            typed = parsed;
        }

        var p = new Party
        {
            Id = Guid.NewGuid(),
            Name = req.Name.Trim(),
            PartyType = typed,
            TaxNo   = string.IsNullOrWhiteSpace(req.TaxNo)   ? null : req.TaxNo.Trim(),
            Phone   = string.IsNullOrWhiteSpace(req.Phone)   ? null : req.Phone.Trim(),
            Email   = string.IsNullOrWhiteSpace(req.Email)   ? null : req.Email.Trim(),
            Address = string.IsNullOrWhiteSpace(req.Address) ? null : req.Address.Trim(),
            City    = string.IsNullOrWhiteSpace(req.City)    ? null : req.City.Trim(),
            Notes   = string.IsNullOrWhiteSpace(req.Notes)   ? null : req.Notes.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _db.Parties.Add(p);
        await _db.SaveChangesAsync(ct);

        return Map(p);
    }

    internal static PartyDto Map(Party p) => new()
    {
        Id        = p.Id,
        Name      = p.Name,
        PartyType = p.PartyType.ToString(),
        TaxNo     = p.TaxNo,
        Phone     = p.Phone,
        Email     = p.Email,
        Address   = p.Address,
        City      = p.City,
        Notes     = p.Notes,
        IsActive  = p.IsActive,
        CreatedAt = p.CreatedAt
    };
}

public record GetPartiesQuery(
    string? Search,
    string? PartyType,
    int Page,
    int PageSize
) : IRequest<List<PartyDto>>;

public class GetPartiesQueryHandler : IRequestHandler<GetPartiesQuery, List<PartyDto>>
{
    private readonly IApplicationDbContext _db;
    public GetPartiesQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<List<PartyDto>> Handle(GetPartiesQuery req, CancellationToken ct)
    {
        var q = _db.Parties.AsNoTracking().Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var s = req.Search.Trim().ToLower();
            q = q.Where(p =>
                p.Name.ToLower().Contains(s)
                || (p.TaxNo != null && p.TaxNo.ToLower().Contains(s))
                || (p.City  != null && p.City.ToLower().Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(req.PartyType)
            && Enum.TryParse<PartyType>(req.PartyType, true, out var t))
        {
            // "Both" matches every record explicitly typed as Both, plus any
            // record that is asked for as Both — keep the symmetry simple.
            q = q.Where(p => p.PartyType == t || p.PartyType == PartyType.Both);
        }

        var page     = req.Page     <= 0 ? 1  : req.Page;
        var pageSize = req.PageSize <= 0 ? 50 : Math.Min(req.PageSize, 200);

        var rows = await q.OrderBy(p => p.Name)
                          .Skip((page - 1) * pageSize)
                          .Take(pageSize)
                          .ToListAsync(ct);

        return rows.Select(CreatePartyCommandHandler.Map).ToList();
    }
}
