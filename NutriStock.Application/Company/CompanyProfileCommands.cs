using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.Company;

// ─────────────────────────────────────────────────────────────────
// Sprint 15 — single-row company profile read & upsert
// ─────────────────────────────────────────────────────────────────

public class CompanyProfileDto
{
    public Guid    Id        { get; set; }
    public string  Name      { get; set; } = string.Empty;
    public string  Industry  { get; set; } = "General";
    public string? TaxNo     { get; set; }
    public string? Phone     { get; set; }
    public string? Email     { get; set; }
    public string? Address   { get; set; }
    public string  Currency  { get; set; } = "TRY";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public record GetCompanyProfileQuery() : IRequest<CompanyProfileDto?>;

public class GetCompanyProfileQueryHandler
    : IRequestHandler<GetCompanyProfileQuery, CompanyProfileDto?>
{
    private readonly IApplicationDbContext _db;
    public GetCompanyProfileQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<CompanyProfileDto?> Handle(GetCompanyProfileQuery req, CancellationToken ct)
    {
        var p = await _db.CompanyProfiles.AsNoTracking().FirstOrDefaultAsync(ct);
        if (p == null) return null;
        return Map(p);
    }

    internal static CompanyProfileDto Map(CompanyProfile p) => new()
    {
        Id        = p.Id,
        Name      = p.Name,
        Industry  = p.Industry,
        TaxNo     = p.TaxNo,
        Phone     = p.Phone,
        Email     = p.Email,
        Address   = p.Address,
        Currency  = p.Currency,
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt
    };
}

public class UpsertCompanyProfileCommand : IRequest<CompanyProfileDto>
{
    public string  Name     { get; set; } = string.Empty;
    public string? Industry { get; set; }
    public string? TaxNo    { get; set; }
    public string? Phone    { get; set; }
    public string? Email    { get; set; }
    public string? Address  { get; set; }
    public string? Currency { get; set; }
}

public class UpsertCompanyProfileCommandHandler
    : IRequestHandler<UpsertCompanyProfileCommand, CompanyProfileDto>
{
    private readonly IApplicationDbContext _db;
    public UpsertCompanyProfileCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<CompanyProfileDto> Handle(UpsertCompanyProfileCommand req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new ArgumentException("Firma adı zorunlu.");

        var existing = await _db.CompanyProfiles.FirstOrDefaultAsync(ct);
        var now = DateTime.UtcNow;

        if (existing == null)
        {
            var fresh = new CompanyProfile
            {
                Id = Guid.NewGuid(),
                Name      = req.Name.Trim(),
                Industry  = string.IsNullOrWhiteSpace(req.Industry) ? "General" : req.Industry.Trim(),
                TaxNo     = string.IsNullOrWhiteSpace(req.TaxNo)    ? null      : req.TaxNo.Trim(),
                Phone     = string.IsNullOrWhiteSpace(req.Phone)    ? null      : req.Phone.Trim(),
                Email     = string.IsNullOrWhiteSpace(req.Email)    ? null      : req.Email.Trim(),
                Address   = string.IsNullOrWhiteSpace(req.Address)  ? null      : req.Address.Trim(),
                Currency  = string.IsNullOrWhiteSpace(req.Currency) ? "TRY"     : req.Currency.Trim().ToUpperInvariant(),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.CompanyProfiles.Add(fresh);
            await _db.SaveChangesAsync(ct);
            return GetCompanyProfileQueryHandler.Map(fresh);
        }
        else
        {
            existing.Name = req.Name.Trim();
            if (!string.IsNullOrWhiteSpace(req.Industry)) existing.Industry = req.Industry.Trim();
            if (!string.IsNullOrWhiteSpace(req.TaxNo))    existing.TaxNo    = req.TaxNo.Trim();
            if (!string.IsNullOrWhiteSpace(req.Phone))    existing.Phone    = req.Phone.Trim();
            if (!string.IsNullOrWhiteSpace(req.Email))    existing.Email    = req.Email.Trim();
            if (!string.IsNullOrWhiteSpace(req.Address))  existing.Address  = req.Address.Trim();
            if (!string.IsNullOrWhiteSpace(req.Currency)) existing.Currency = req.Currency.Trim().ToUpperInvariant();
            existing.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
            return GetCompanyProfileQueryHandler.Map(existing);
        }
    }
}
