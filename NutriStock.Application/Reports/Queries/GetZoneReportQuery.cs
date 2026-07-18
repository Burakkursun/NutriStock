using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Reports.Queries;

// ─────────────────────────────────────────────────────────────────
// Sprint 12 — Şantiye / Bölge Raporu
//
// Aggregates every OUT-type Transaction in a date range, grouped by
// DestinationZone (Excel's "Kullanılan Bölge"). Answers questions like:
//
//   "BODRUM şantiyesine bu ay ne kadar gönderdik (adet, tutar)?"
//   "Hangi şantiye en çok masraf yapıyor?"
//   "BODRUM en çok hangi 5 ürünü tüketti?"
//
// The query is INTENTIONALLY small: backend does the heavy lifting, the
// mobile UI just renders. From → To is half-open (To is exclusive) so
// month boundaries are easy to reason about.
// ─────────────────────────────────────────────────────────────────

public record GetZoneReportQuery(DateTime From, DateTime To) : IRequest<ZoneReportDto>;

public class ZoneReportDto
{
    public DateTime From { get; set; }
    public DateTime To   { get; set; }
    public int TotalTransactions { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal TotalAmount   { get; set; }
    public List<ZoneRow> Zones { get; set; } = new();
    public List<UnassignedRow> Unassigned { get; set; } = new(); // OUT rows with no zone
}

public class ZoneRow
{
    public string Zone { get; set; } = "";
    public int  TransactionCount { get; set; }
    public decimal Quantity { get; set; }
    public decimal Amount   { get; set; }
    public List<ZoneTopProduct> TopProducts { get; set; } = new();
}

public class ZoneTopProduct
{
    public Guid    ProductId   { get; set; }
    public string  ProductName { get; set; } = "";
    public string? Sku         { get; set; }
    public string? Unit        { get; set; }
    public decimal Quantity    { get; set; }
    public decimal Amount      { get; set; }
}

public class UnassignedRow
{
    public int TransactionCount { get; set; }
    public decimal Quantity { get; set; }
    public decimal Amount   { get; set; }
}

public class GetZoneReportQueryHandler : IRequestHandler<GetZoneReportQuery, ZoneReportDto>
{
    private readonly IApplicationDbContext _db;
    public GetZoneReportQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<ZoneReportDto> Handle(GetZoneReportQuery req, CancellationToken ct)
    {
        // Defensive bounds — caller can omit either endpoint and we fall
        // back to "current month, half-open".
        var from = req.From == default ? new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1) : req.From;
        var to   = req.To   == default ? from.AddMonths(1) : req.To;

        var window = _db.Transactions.AsNoTracking()
            .Include(t => t.Product)
            .Where(t => t.TransactionType == TransactionType.OUT
                     && t.TransactionDate >= from
                     && t.TransactionDate <  to);

        var dto = new ZoneReportDto { From = from, To = to };

        // 1) Headline totals across all OUT rows in window
        dto.TotalTransactions = await window.CountAsync(ct);
        dto.TotalQuantity = await window.SumAsync(t => (decimal?)t.Quantity, ct) ?? 0m;
        dto.TotalAmount   = await window.SumAsync(t => (decimal?)t.UnitPriceAtTransaction * t.Quantity, ct) ?? 0m;

        // 2) Unassigned bucket — OUT rows with null/empty zone. Surfaced
        //    so users can see "how much we still don't track by zone".
        var unassignedQ = window.Where(t => t.DestinationZone == null || t.DestinationZone == "");
        var unassignedCount = await unassignedQ.CountAsync(ct);
        if (unassignedCount > 0)
        {
            dto.Unassigned.Add(new UnassignedRow
            {
                TransactionCount = unassignedCount,
                Quantity = await unassignedQ.SumAsync(t => (decimal?)t.Quantity, ct) ?? 0m,
                Amount   = await unassignedQ.SumAsync(t => (decimal?)t.UnitPriceAtTransaction * t.Quantity, ct) ?? 0m
            });
        }

        // 3) Per-zone aggregate (only rows that have a zone)
        var grouped = await window
            .Where(t => t.DestinationZone != null && t.DestinationZone != "")
            .GroupBy(t => t.DestinationZone!)
            .Select(g => new
            {
                Zone = g.Key,
                Cnt  = g.Count(),
                Qty  = g.Sum(t => (decimal?)t.Quantity) ?? 0m,
                Amt  = g.Sum(t => (decimal?)t.UnitPriceAtTransaction * t.Quantity) ?? 0m
            })
            .OrderByDescending(x => x.Amt)
            .ToListAsync(ct);

        foreach (var z in grouped)
        {
            // 4) Top 5 products per zone (separate query — keeps SQL simple)
            var top = await window
                .Where(t => t.DestinationZone == z.Zone)
                .GroupBy(t => new { t.ProductId })
                .Select(g => new
                {
                    g.Key.ProductId,
                    ProductName = g.Select(x => x.Product != null ? x.Product.Name : "").FirstOrDefault() ?? "",
                    Sku         = g.Select(x => x.Product != null ? x.Product.Sku  : null).FirstOrDefault(),
                    Unit        = g.Select(x => x.Product != null ? x.Product.Unit.ToString() : null).FirstOrDefault(),
                    Qty         = g.Sum(x => (decimal?)x.Quantity) ?? 0m,
                    Amt         = g.Sum(x => (decimal?)x.UnitPriceAtTransaction * x.Quantity) ?? 0m
                })
                .OrderByDescending(x => x.Amt)
                .Take(5)
                .ToListAsync(ct);

            dto.Zones.Add(new ZoneRow
            {
                Zone = z.Zone,
                TransactionCount = z.Cnt,
                Quantity = z.Qty,
                Amount   = z.Amt,
                TopProducts = top.Select(t => new ZoneTopProduct
                {
                    ProductId   = t.ProductId,
                    ProductName = t.ProductName,
                    Sku         = t.Sku,
                    Unit        = t.Unit,
                    Quantity    = t.Qty,
                    Amount      = t.Amt
                }).ToList()
            });
        }

        return dto;
    }
}
