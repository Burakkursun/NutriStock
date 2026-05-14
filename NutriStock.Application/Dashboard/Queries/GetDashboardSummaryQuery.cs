using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Dashboard.Queries;

/// <summary>
/// Aggregates the live numbers powering the mobile Dashboard tab.
/// Read-only; runs against AsNoTracking() and joins Shelf→Warehouse for the
/// low-stock list so the user can immediately see where the alerted item lives.
/// </summary>
public record GetDashboardSummaryQuery : IRequest<DashboardSummaryDto>;

public class GetDashboardSummaryQueryHandler
    : IRequestHandler<GetDashboardSummaryQuery, DashboardSummaryDto>
{
    private const decimal LowStockThreshold = 10m;

    private readonly IApplicationDbContext _db;

    public GetDashboardSummaryQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardSummaryDto> Handle(
        GetDashboardSummaryQuery request,
        CancellationToken cancellationToken)
    {
        // Pull the products with their batches + Shelf/Warehouse joined.
        // We materialize in-memory so we can use the same MappingProfile-style
        // aggregations (TotalQuantity, nearest shelf) without SQL translation
        // gymnastics — the dataset is small enough at this scale.
        var products = await _db.Products
            .AsNoTracking()
            .Include(p => p.StockBatches)
                .ThenInclude(b => b.Shelf)
                    .ThenInclude(s => s.Warehouse)
            .ToListAsync(cancellationToken);

        // ─── Total inventory value = Σ (batch.Quantity * product.UnitPrice) ───
        decimal totalValue = 0m;
        foreach (var p in products)
        {
            if (p.StockBatches == null) continue;
            foreach (var b in p.StockBatches)
            {
                totalValue += b.Quantity * p.UnitPrice;
            }
        }

        // ─── Total products: count every Product row, even zero-stock ones,
        //      because soft-deleted products still belong to the catalog. ───
        int totalProducts = products.Count;

        // ─── Active locations: distinct shelves carrying any positive batch ───
        int activeLocations = products
            .SelectMany(p => p.StockBatches ?? Enumerable.Empty<NutriStock.Domain.Entities.StockBatch>())
            .Where(b => b.Quantity > 0 && b.Shelf != null)
            .Select(b => b.Shelf!.Id)
            .Distinct()
            .Count();

        // ─── Low-stock products: total qty in (0, threshold) ─────────────────
        // Zero-stock products are excluded because they're effectively
        // soft-deleted; a stock of "0" doesn't need an alert badge, it needs
        // to be re-added or hidden.
        var lowStock = products
            .Select(p =>
            {
                var batches = (p.StockBatches ?? Enumerable.Empty<NutriStock.Domain.Entities.StockBatch>())
                    .Where(b => b.Quantity > 0)
                    .ToList();
                var totalQty = batches.Sum(b => b.Quantity);
                var nearest = batches
                    .OrderBy(b => b.ExpirationDate)
                    .FirstOrDefault();
                return new LowStockProductDto
                {
                    Id = p.Id,
                    Name = p.Name ?? string.Empty,
                    Barcode = p.Barcode ?? string.Empty,
                    Unit = p.Unit.ToString(),
                    TotalQuantity = totalQty,
                    ShelfCode = nearest?.Shelf?.ShelfCode ?? string.Empty,
                    WarehouseName = nearest?.Shelf?.Warehouse?.Name ?? string.Empty,
                };
            })
            .Where(dto => dto.TotalQuantity > 0 && dto.TotalQuantity < LowStockThreshold)
            .OrderBy(dto => dto.TotalQuantity)
            .ToList();

        return new DashboardSummaryDto
        {
            TotalInventoryValue = totalValue,
            Currency = "TRY",
            TotalProductCount = totalProducts,
            ActiveLocationsCount = activeLocations,
            LowStockProducts = lowStock
        };
    }
}
