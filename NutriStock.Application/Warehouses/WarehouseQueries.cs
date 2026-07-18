using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Warehouses;

// ─────────────────────────────────────────────────────────────────
// Faz 1 (Sprint 1B) — depo/raf okuma yüzeyi.
// ─────────────────────────────────────────────────────────────────

/// <summary>Tüm depolar, raf + stok özetiyle. Depo yönetim ekranının listesi.</summary>
public record GetWarehousesQuery : IRequest<List<WarehouseDto>>;

public class GetWarehousesQueryHandler : IRequestHandler<GetWarehousesQuery, List<WarehouseDto>>
{
    private readonly IApplicationDbContext _db;

    public GetWarehousesQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<List<WarehouseDto>> Handle(GetWarehousesQuery request, CancellationToken ct)
    {
        // Tek sorguda projeksiyon — depo sayısı küçük olduğu için (tipik < 20)
        // alt sorgular maliyetli değil.
        return await _db.Warehouses
            .AsNoTracking()
            .OrderBy(w => w.Name)
            .Select(w => new WarehouseDto
            {
                Id = w.Id,
                Name = w.Name,
                TempType = w.TempType.ToString(),
                ShelfCount = _db.Shelves.Count(s => s.WarehouseId == w.Id),
                ProductCount = _db.StockBatches
                    .Where(b => b.Shelf.WarehouseId == w.Id && b.Quantity > 0)
                    .Select(b => b.ProductId)
                    .Distinct()
                    .Count(),
                TotalQuantity = _db.StockBatches
                    .Where(b => b.Shelf.WarehouseId == w.Id && b.Quantity > 0)
                    .Sum(b => (decimal?)b.Quantity) ?? 0m
            })
            .ToListAsync(ct);
    }
}

/// <summary>Bir deponun rafları, raf başına stok özetiyle.</summary>
public record GetWarehouseShelvesQuery(Guid WarehouseId) : IRequest<List<ShelfDto>?>;

public class GetWarehouseShelvesQueryHandler : IRequestHandler<GetWarehouseShelvesQuery, List<ShelfDto>?>
{
    private readonly IApplicationDbContext _db;

    public GetWarehouseShelvesQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<List<ShelfDto>?> Handle(GetWarehouseShelvesQuery request, CancellationToken ct)
    {
        var exists = await _db.Warehouses.AnyAsync(w => w.Id == request.WarehouseId, ct);
        if (!exists) return null;

        return await _db.Shelves
            .AsNoTracking()
            .Where(s => s.WarehouseId == request.WarehouseId)
            .OrderBy(s => s.ShelfCode)
            .Select(s => new ShelfDto
            {
                Id = s.Id,
                ShelfCode = s.ShelfCode,
                ProductCount = _db.StockBatches
                    .Where(b => b.ShelfId == s.Id && b.Quantity > 0)
                    .Select(b => b.ProductId)
                    .Distinct()
                    .Count(),
                TotalQuantity = _db.StockBatches
                    .Where(b => b.ShelfId == s.Id && b.Quantity > 0)
                    .Sum(b => (decimal?)b.Quantity) ?? 0m
            })
            .ToListAsync(ct);
    }
}

/// <summary>
/// Bir ürünün raf bazında dağılımı — transfer ekranının "nereden" seçicisi.
/// </summary>
public record GetProductShelvesQuery(Guid ProductId) : IRequest<List<ProductShelfDto>>;

public class GetProductShelvesQueryHandler : IRequestHandler<GetProductShelvesQuery, List<ProductShelfDto>>
{
    private readonly IApplicationDbContext _db;

    public GetProductShelvesQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<List<ProductShelfDto>> Handle(GetProductShelvesQuery request, CancellationToken ct)
    {
        return await _db.StockBatches
            .AsNoTracking()
            .Where(b => b.ProductId == request.ProductId && b.Quantity > 0)
            .GroupBy(b => new
            {
                b.ShelfId,
                b.Shelf.ShelfCode,
                b.Shelf.WarehouseId,
                WarehouseName = b.Shelf.Warehouse.Name
            })
            .Select(g => new ProductShelfDto
            {
                ShelfId = g.Key.ShelfId,
                ShelfCode = g.Key.ShelfCode,
                WarehouseId = g.Key.WarehouseId,
                WarehouseName = g.Key.WarehouseName,
                Quantity = g.Sum(b => b.Quantity)
            })
            .OrderBy(x => x.WarehouseName)
            .ThenBy(x => x.ShelfCode)
            .ToListAsync(ct);
    }
}
