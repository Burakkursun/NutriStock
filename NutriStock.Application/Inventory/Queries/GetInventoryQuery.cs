using MediatR;
using Microsoft.EntityFrameworkCore;
using AutoMapper;
using NutriStock.Application.Interfaces;
using NutriStock.Application.DTOs;

namespace NutriStock.Application.Inventory.Queries;

/// <summary>
/// Sprint 5C — Inventory list supports search + filter + pagination so the
/// mobile UI stays smooth at 250+ products.
///
/// Filter semantics:
///   • Search (Name OR Barcode, case-insensitive) → SQL WHERE so we don't
///     materialize thousands of rows on each keystroke.
///   • LowStockOnly → applied in-memory after AutoMapper computes TotalQuantity
///     because it depends on the aggregated batch sum.
///   • ExpiringWithinDays → in-memory on NearestExpirationDate (also aggregate).
///   • ShelfCode → exact match on the projected ShelfCode.
///   • SortBy → "name" (default) | "quantity" | "expiration" | "value"
///   • SortDir → "asc" (default) | "desc"
///
/// Pagination defaults:
///   page=1, pageSize=30 (max 100 to protect the server).
/// </summary>
public record GetInventoryQuery(
    string? Search,
    bool LowStockOnly,
    int? ExpiringWithinDays,
    string? ShelfCode,
    string? SortBy,
    string? SortDir,
    int Page,
    int PageSize,
    // Faz 1 (Sprint 1B): depo bazlı görünüm. Dolu geldiğinde partiler bu
    // depoya FİLTRELENEREK yüklenir — TotalQuantity, SKT, raf bilgisi hepsi
    // yalnız o deponun stoğunu yansıtır ve o depoda stoğu olmayan ürünler
    // listeden düşer. Boşken davranış eskisiyle birebir aynı.
    Guid? WarehouseId = null,
    // Faz 1 (Sprint 1C): kategori filtresi — SQL seviyesinde tam eşleşme.
    string? Category = null
) : IRequest<PagedResult<InventoryItemDto>>;

public class GetInventoryQueryHandler
    : IRequestHandler<GetInventoryQuery, PagedResult<InventoryItemDto>>
{
    private const int DefaultPageSize = 30;
    private const int MaxPageSize = 100;
    private const decimal LowStockThreshold = 10m;

    private readonly IApplicationDbContext _context;
    private readonly IMapper _mapper;

    public GetInventoryQueryHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper = mapper;
    }

    public async Task<PagedResult<InventoryItemDto>> Handle(
        GetInventoryQuery request,
        CancellationToken cancellationToken)
    {
        // ─── Normalize parameters ─────────────────────────────────────────
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize <= 0
            ? DefaultPageSize
            : Math.Min(request.PageSize, MaxPageSize);

        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var sortBy = (request.SortBy ?? "name").ToLowerInvariant();
        var sortDir = (request.SortDir ?? "asc").ToLowerInvariant();
        var descending = sortDir == "desc";

        // ─── SQL filter (search) ──────────────────────────────────────────
        // Use case-insensitive ILIKE via EF.Functions.ILike on Npgsql so we
        // don't pay the ToLower-both-sides penalty.
        IQueryable<NutriStock.Domain.Entities.Product> query = _context.Products
            .AsNoTracking()
            .Include(p => p.StockBatches
                .Where(b => request.WarehouseId == null
                         || b.Shelf.WarehouseId == request.WarehouseId.Value))
                .ThenInclude(b => b.Shelf)
                    .ThenInclude(s => s.Warehouse);

        // Depo görünümünde o depoda hiç stoğu olmayan ürünler listelenmez —
        // "bu depoda ne var?" sorusunun cevabı sıfırlarla dolmasın.
        if (request.WarehouseId.HasValue)
        {
            var wid = request.WarehouseId.Value;
            query = query.Where(p => p.StockBatches.Any(
                b => b.Quantity > 0 && b.Shelf.WarehouseId == wid));
        }

        if (search != null)
        {
            // Provider-agnostic case-insensitive contains. EF translates
            // ToLower().Contains() to LOWER(col) LIKE '%lower%' which is
            // fine on PostgreSQL — and keeps the Application project free
            // of any Npgsql package reference.
            var lower = search.ToLowerInvariant();
            query = query.Where(p =>
                (p.Name != null && p.Name.ToLower().Contains(lower)) ||
                (p.Barcode != null && p.Barcode.ToLower().Contains(lower)));
        }

        // Faz 1 (Sprint 1C): kategori filtresi — IX_Products_Category index'ini kullanır.
        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var cat = request.Category.Trim();
            query = query.Where(p => p.Category == cat);
        }

        // Materialize the search-filtered universe so AutoMapper can compute
        // its aggregates (TotalQuantity, NearestExpirationDate, etc.).
        var productEntities = await query.ToListAsync(cancellationToken);

        // ─── DTO mapping ──────────────────────────────────────────────────
        var mapped = _mapper.Map<List<InventoryItemDto>>(productEntities);

        // ─── In-memory filters (depend on aggregated fields) ──────────────
        IEnumerable<InventoryItemDto> filtered = mapped;

        if (request.LowStockOnly)
        {
            filtered = filtered.Where(d =>
                d.TotalQuantity > 0 && d.TotalQuantity < LowStockThreshold);
        }

        if (request.ExpiringWithinDays.HasValue && request.ExpiringWithinDays.Value > 0)
        {
            var horizon = DateTime.UtcNow.AddDays(request.ExpiringWithinDays.Value);
            var now = DateTime.UtcNow;
            filtered = filtered.Where(d =>
                d.NearestExpirationDate.HasValue
                && d.NearestExpirationDate.Value >= now
                && d.NearestExpirationDate.Value <= horizon);
        }

        if (!string.IsNullOrWhiteSpace(request.ShelfCode))
        {
            var sc = request.ShelfCode.Trim();
            filtered = filtered.Where(d =>
                string.Equals(d.ShelfCode, sc, StringComparison.OrdinalIgnoreCase));
        }

        // ─── Sort ─────────────────────────────────────────────────────────
        filtered = sortBy switch
        {
            "quantity" => descending
                ? filtered.OrderByDescending(d => d.TotalQuantity)
                : filtered.OrderBy(d => d.TotalQuantity),
            "expiration" => descending
                ? filtered.OrderByDescending(d => d.NearestExpirationDate ?? DateTime.MaxValue)
                : filtered.OrderBy(d => d.NearestExpirationDate ?? DateTime.MaxValue),
            _ => descending
                ? filtered.OrderByDescending(d => d.Name)
                : filtered.OrderBy(d => d.Name),
        };

        var filteredList = filtered.ToList();
        var totalCount = filteredList.Count;

        // ─── Paginate ─────────────────────────────────────────────────────
        var pageItems = filteredList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return PagedResult<InventoryItemDto>.Create(pageItems, totalCount, page, pageSize);
    }
}
