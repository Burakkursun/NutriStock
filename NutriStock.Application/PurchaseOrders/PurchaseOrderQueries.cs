using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.PurchaseOrders;

// ─────────────────────────────────────────────────────────────────
// Faz 3A — satın alma siparişi okuma yüzeyi.
// ─────────────────────────────────────────────────────────────────

public record GetPurchaseOrdersQuery(
    string? Search, string? Status, Guid? PartyId, int Page, int PageSize
) : IRequest<List<PurchaseOrderDto>>;

public class GetPurchaseOrdersQueryHandler : IRequestHandler<GetPurchaseOrdersQuery, List<PurchaseOrderDto>>
{
    private readonly IApplicationDbContext _db;
    public GetPurchaseOrdersQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<List<PurchaseOrderDto>> Handle(GetPurchaseOrdersQuery req, CancellationToken ct)
    {
        var page = req.Page < 1 ? 1 : req.Page;
        var pageSize = req.PageSize <= 0 ? 30 : Math.Min(req.PageSize, 100);

        var q = _db.PurchaseOrders.AsNoTracking().Include(p => p.Party).Include(p => p.Lines).AsQueryable();

        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var s = req.Search.Trim().ToLower();
            q = q.Where(p => p.OrderNo.ToLower().Contains(s)
                          || (p.Party != null && p.Party.Name.ToLower().Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(req.Status)
            && Enum.TryParse<Domain.Enums.PurchaseOrderStatus>(req.Status, true, out var st))
            q = q.Where(p => p.Status == st);
        if (req.PartyId.HasValue)
            q = q.Where(p => p.PartyId == req.PartyId);

        var rows = await q
            .OrderByDescending(p => p.OrderDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        return rows.Select(ToDto).ToList();
    }

    internal static PurchaseOrderDto ToDto(PurchaseOrder p)
    {
        var ordered = p.Lines.Sum(l => l.Quantity);
        var received = p.Lines.Sum(l => l.ReceivedQuantity);
        return new PurchaseOrderDto
        {
            Id = p.Id,
            OrderNo = p.OrderNo,
            Status = p.Status.ToString(),
            PartyId = p.PartyId,
            PartyName = p.Party?.Name,
            OrderDate = p.OrderDate,
            ExpectedDate = p.ExpectedDate,
            TotalAmount = p.TotalAmount,
            Notes = p.Notes,
            CreatedAt = p.CreatedAt,
            LineCount = p.Lines.Count,
            ReceivedPercent = ordered > 0 ? (int)Math.Round(received / ordered * 100) : 0,
        };
    }
}

public record GetPurchaseOrderByIdQuery(Guid Id) : IRequest<PurchaseOrderDto?>;

public class GetPurchaseOrderByIdQueryHandler : IRequestHandler<GetPurchaseOrderByIdQuery, PurchaseOrderDto?>
{
    private readonly IApplicationDbContext _db;
    public GetPurchaseOrderByIdQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<PurchaseOrderDto?> Handle(GetPurchaseOrderByIdQuery req, CancellationToken ct)
    {
        var p = await _db.PurchaseOrders.AsNoTracking()
            .Include(x => x.Party)
            .Include(x => x.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(x => x.Id == req.Id, ct);
        if (p == null) return null;

        var dto = GetPurchaseOrdersQueryHandler.ToDto(p);
        dto.Lines = p.Lines.Select(l => new PurchaseOrderLineDto
        {
            Id = l.Id,
            ProductId = l.ProductId,
            ProductName = l.Product?.Name,
            Barcode = l.Product?.Barcode,
            Unit = l.Product?.Unit.ToString(),
            Quantity = l.Quantity,
            ReceivedQuantity = l.ReceivedQuantity,
            Remaining = l.Remaining,
            UnitPrice = l.UnitPrice,
            LineTotal = l.Quantity * l.UnitPrice,
            ShelfCode = l.ShelfCode,
            Note = l.Note,
        }).ToList();
        return dto;
    }
}
