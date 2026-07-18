using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Parties;

// ─────────────────────────────────────────────────────────────────
// Sprint 19 — Party (cari) ledger
//
// PartyLedgerDto: tek bir party için bakiye + son hareketler.
// Hareket tipleri:
//   Document(PurchaseIn / Sale / Return) — totalAmount ile yön
//   Payment(Incoming / Outgoing)         — amount ile yön
//
// Bakiye konvansiyonu (bizim açımızdan):
//   + (positive)  → party bize borçludur (alacaklıyız)
//   − (negative)  → biz party'ye borçluyuz
//
// Yön matrisi:
//   Sale         → +totalAmount  (müşteri borçlandı)
//   Return       → +totalAmount  (sale return — müşteriye geri ödenecek = negatif yön)
//                                 Note: ikiye bölmek yerine, Return'in altında
//                                 PartyType'a bakıp Customer ise +, Supplier ise −
//                                 ama biz daha basit tutalım: kullanıcı dokümanı
//                                 oluştururken net yönü manuel girer.
//   PurchaseIn   → -totalAmount  (biz borçlandık)
//   Adjustment   → 0             (stok düzeltmesi, parasal değil)
//   PaymentIncoming → -amount    (müşteri ödeme yaptı, alacak azaldı)
//   PaymentOutgoing → +amount    (biz ödedik, borç azaldı)
// ─────────────────────────────────────────────────────────────────

public record GetPartyLedgerQuery(Guid PartyId, int Take) : IRequest<PartyLedgerDto?>;

public class PartyLedgerDto
{
    public Guid    PartyId   { get; set; }
    public string  PartyName { get; set; } = string.Empty;
    public string  PartyType { get; set; } = "Supplier";

    public decimal Balance       { get; set; }
    public decimal TotalSales    { get; set; }
    public decimal TotalPurchases{ get; set; }
    public decimal TotalReturns  { get; set; }
    public decimal TotalIncoming { get; set; }
    public decimal TotalOutgoing { get; set; }

    public int DocumentCount { get; set; }
    public int PaymentCount  { get; set; }

    public List<LedgerEntryDto> Entries { get; set; } = new();
}

public class LedgerEntryDto
{
    public DateTime Date       { get; set; }
    public string   Kind       { get; set; } = "Document"; // "Document" or "Payment"
    public string   SubKind    { get; set; } = string.Empty; // PurchaseIn / Sale / Return / Adjustment / Incoming / Outgoing
    public Guid     SourceId   { get; set; }
    public string?  Reference  { get; set; }                 // doc no / payment ref
    public string?  Notes      { get; set; }
    public decimal  Amount     { get; set; }                 // signed (+ = bize doğru)
    public decimal  RunningBalance { get; set; }
}

public class GetPartyLedgerQueryHandler
    : IRequestHandler<GetPartyLedgerQuery, PartyLedgerDto?>
{
    private readonly IApplicationDbContext _db;
    public GetPartyLedgerQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<PartyLedgerDto?> Handle(GetPartyLedgerQuery req, CancellationToken ct)
    {
        var party = await _db.Parties.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == req.PartyId, ct);
        if (party == null) return null;

        var dto = new PartyLedgerDto
        {
            PartyId   = party.Id,
            PartyName = party.Name,
            PartyType = party.PartyType.ToString()
        };

        var docs = await _db.Documents.AsNoTracking()
            .Where(d => d.PartyId == req.PartyId)
            .OrderBy(d => d.DocumentDate)
            .ToListAsync(ct);

        var pays = await _db.Payments.AsNoTracking()
            .Where(p => p.PartyId == req.PartyId)
            .OrderBy(p => p.PaymentDate)
            .ToListAsync(ct);

        // ── Build typed entries with signed amounts ──
        var entries = new List<LedgerEntryDto>();

        foreach (var d in docs)
        {
            decimal signed = 0m;
            switch (d.DocumentType)
            {
                case DocumentType.Sale:       signed = +d.TotalAmount; dto.TotalSales     += d.TotalAmount; break;
                case DocumentType.PurchaseIn: signed = -d.TotalAmount; dto.TotalPurchases += d.TotalAmount; break;
                case DocumentType.Return:
                    // İade — counterparty'nin tipine göre işareti çevir:
                    //   Supplier'a iade  → biz daha az borçluyuz → +
                    //   Customer'dan iade → biz daha az alacaklıyız → -
                    signed = party.PartyType == PartyType.Supplier ? +d.TotalAmount : -d.TotalAmount;
                    dto.TotalReturns += d.TotalAmount;
                    break;
                case DocumentType.Adjustment: signed = 0m; break;
            }
            entries.Add(new LedgerEntryDto
            {
                Date      = d.DocumentDate,
                Kind      = "Document",
                SubKind   = d.DocumentType.ToString(),
                SourceId  = d.Id,
                Reference = d.DocumentNo,
                Notes     = d.Notes,
                Amount    = signed
            });
        }

        foreach (var p in pays)
        {
            decimal signed = p.Direction == PaymentDirection.Incoming ? -p.Amount : +p.Amount;
            if (p.Direction == PaymentDirection.Incoming) dto.TotalIncoming += p.Amount;
            else                                          dto.TotalOutgoing += p.Amount;

            entries.Add(new LedgerEntryDto
            {
                Date      = p.PaymentDate,
                Kind      = "Payment",
                SubKind   = p.Direction.ToString(),
                SourceId  = p.Id,
                Reference = p.Reference,
                Notes     = p.Notes,
                Amount    = signed
            });
        }

        // Chronological order
        entries = entries.OrderBy(e => e.Date).ThenBy(e => e.Kind).ToList();

        // Running balance
        decimal running = 0m;
        foreach (var e in entries)
        {
            running += e.Amount;
            e.RunningBalance = running;
        }

        dto.Balance       = running;
        dto.DocumentCount = docs.Count;
        dto.PaymentCount  = pays.Count;

        // Surface only the latest N (most recent first) for the mobile view.
        var take = req.Take <= 0 ? 50 : req.Take;
        dto.Entries = entries.OrderByDescending(e => e.Date).Take(take).ToList();

        return dto;
    }
}

// ─── List Parties with their balance (for the cari list view) ───
public record GetPartyBalancesQuery(string? Search, string? PartyType, int Page, int PageSize)
    : IRequest<List<PartyWithBalanceDto>>;

public class PartyWithBalanceDto : PartyDto
{
    public decimal Balance { get; set; }
}

public class GetPartyBalancesQueryHandler
    : IRequestHandler<GetPartyBalancesQuery, List<PartyWithBalanceDto>>
{
    private readonly IApplicationDbContext _db;
    public GetPartyBalancesQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<List<PartyWithBalanceDto>> Handle(GetPartyBalancesQuery req, CancellationToken ct)
    {
        var q = _db.Parties.AsNoTracking().Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var s = req.Search.Trim().ToLower();
            q = q.Where(p =>
                p.Name.ToLower().Contains(s)
                || (p.TaxNo != null && p.TaxNo.ToLower().Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(req.PartyType)
            && Enum.TryParse<PartyType>(req.PartyType, true, out var t))
        {
            q = q.Where(p => p.PartyType == t || p.PartyType == PartyType.Both);
        }

        var page     = req.Page     <= 0 ? 1  : req.Page;
        var pageSize = req.PageSize <= 0 ? 50 : Math.Min(req.PageSize, 200);
        var rows = await q.OrderBy(p => p.Name)
                          .Skip((page - 1) * pageSize)
                          .Take(pageSize)
                          .ToListAsync(ct);

        var ids = rows.Select(p => p.Id).ToList();

        // Aggregate balances per party in a single round-trip each
        var docTotals = await _db.Documents.AsNoTracking()
            .Where(d => d.PartyId != null && ids.Contains(d.PartyId.Value))
            .Select(d => new { d.PartyId, d.DocumentType, d.TotalAmount })
            .ToListAsync(ct);
        var payTotals = await _db.Payments.AsNoTracking()
            .Where(p => ids.Contains(p.PartyId))
            .Select(p => new { p.PartyId, p.Direction, p.Amount })
            .ToListAsync(ct);

        var partyTypeById = rows.ToDictionary(p => p.Id, p => p.PartyType);
        var balances = new Dictionary<Guid, decimal>();
        foreach (var d in docTotals)
        {
            if (!d.PartyId.HasValue) continue;
            var pt = partyTypeById.GetValueOrDefault(d.PartyId.Value, PartyType.Supplier);
            decimal signed = 0m;
            switch (d.DocumentType)
            {
                case DocumentType.Sale:       signed = +d.TotalAmount; break;
                case DocumentType.PurchaseIn: signed = -d.TotalAmount; break;
                case DocumentType.Return:     signed = pt == PartyType.Supplier ? +d.TotalAmount : -d.TotalAmount; break;
                case DocumentType.Adjustment: signed = 0m; break;
            }
            balances[d.PartyId.Value] = balances.GetValueOrDefault(d.PartyId.Value, 0m) + signed;
        }
        foreach (var p in payTotals)
        {
            decimal signed = p.Direction == PaymentDirection.Incoming ? -p.Amount : +p.Amount;
            balances[p.PartyId] = balances.GetValueOrDefault(p.PartyId, 0m) + signed;
        }

        return rows.Select(p => new PartyWithBalanceDto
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
            CreatedAt = p.CreatedAt,
            Balance   = balances.GetValueOrDefault(p.Id, 0m)
        }).ToList();
    }
}

// ─── Create Payment ───
public class CreatePaymentCommand : IRequest<Guid>
{
    public Guid    PartyId   { get; set; }
    public string  Direction { get; set; } = "Incoming"; // "Incoming" | "Outgoing"
    public string  Method    { get; set; } = "Cash";
    public decimal Amount    { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string? Reference { get; set; }
    public string? Notes     { get; set; }
}

public class CreatePaymentCommandHandler : IRequestHandler<CreatePaymentCommand, Guid>
{
    private readonly IApplicationDbContext _db;
    public CreatePaymentCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<Guid> Handle(CreatePaymentCommand req, CancellationToken ct)
    {
        if (req.Amount <= 0m)
            throw new ArgumentException("Tutar pozitif olmalı.");

        var party = await _db.Parties.FirstOrDefaultAsync(p => p.Id == req.PartyId, ct)
            ?? throw new ArgumentException("Firma bulunamadı.");

        var dir = Enum.TryParse<PaymentDirection>(req.Direction, true, out var d) ? d : PaymentDirection.Incoming;
        var met = Enum.TryParse<PaymentMethod>(req.Method, true, out var m)       ? m : PaymentMethod.Cash;

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            PartyId   = party.Id,
            Direction = dir,
            Method    = met,
            Amount    = req.Amount,
            PaymentDate = req.PaymentDate ?? DateTime.UtcNow,
            Reference = string.IsNullOrWhiteSpace(req.Reference) ? null : req.Reference.Trim(),
            Notes     = string.IsNullOrWhiteSpace(req.Notes)     ? null : req.Notes.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);

        return payment.Id;
    }
}
