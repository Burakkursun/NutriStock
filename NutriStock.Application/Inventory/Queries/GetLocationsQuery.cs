using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Inventory.Queries;

/// <summary>
/// Returns the distinct list of physical shelf locations currently configured
/// in the system. Used by the mobile AddStockScreen to power the Location-field
/// autocomplete so users can quickly re-use existing shelves instead of typing
/// new free-text values every time.
/// </summary>
public record GetLocationsQuery : IRequest<List<LocationDto>>;

public class GetLocationsQueryHandler : IRequestHandler<GetLocationsQuery, List<LocationDto>>
{
    private readonly IApplicationDbContext _context;

    public GetLocationsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<LocationDto>> Handle(GetLocationsQuery request, CancellationToken cancellationToken)
    {
        // Pull every shelf with its parent warehouse, then de-duplicate by
        // (ShelfCode, WarehouseName). We do the distinct in-memory because
        // EF cannot easily translate composite anonymous-type DISTINCT.
        var shelves = await _context.Shelves
            .AsNoTracking()
            .Include(s => s.Warehouse)
            .ToListAsync(cancellationToken);

        return shelves
            .Select(s => new LocationDto
            {
                ShelfCode = s.ShelfCode ?? string.Empty,
                WarehouseName = s.Warehouse != null ? s.Warehouse.Name : string.Empty,
                // Faz 1: transfer/giriş seçicileri ID ile çalışır.
                ShelfId = s.Id,
                WarehouseId = s.WarehouseId
            })
            .Where(l => !string.IsNullOrWhiteSpace(l.ShelfCode))
            .GroupBy(l => new { l.ShelfCode, l.WarehouseName })
            .Select(g => g.First())
            .OrderBy(l => l.WarehouseName)
            .ThenBy(l => l.ShelfCode)
            .ToList();
    }
}
