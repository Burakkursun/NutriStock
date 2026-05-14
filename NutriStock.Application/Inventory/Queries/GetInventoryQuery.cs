using MediatR;
using Microsoft.EntityFrameworkCore;
using AutoMapper;
using NutriStock.Application.Interfaces;
using NutriStock.Application.DTOs;

namespace NutriStock.Application.Inventory.Queries;

public record GetInventoryQuery : IRequest<List<InventoryItemDto>>;

public class GetInventoryQueryHandler : IRequestHandler<GetInventoryQuery, List<InventoryItemDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper _mapper;

    public GetInventoryQueryHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper = mapper;
    }

    public async Task<List<InventoryItemDto>> Handle(GetInventoryQuery request, CancellationToken cancellationToken)
    {
        // 1. Pull products with their full storage graph so the mapper can
        //    surface WarehouseName + ShelfCode without lazy-load N+1 queries.
        //    AsNoTracking() is safe here — we never mutate the read model.
        var products = await _context.Products
            .AsNoTracking()
            .Include(p => p.StockBatches)
                .ThenInclude(b => b.Shelf)
                    .ThenInclude(s => s.Warehouse)
            .ToListAsync(cancellationToken);

        // 2. In-memory mapping (vs ProjectTo) so AutoMapper can evaluate the
        //    aggregate logic in MappingProfile without SQL translation errors.
        var result = _mapper.Map<List<InventoryItemDto>>(products);

        return result;
    }
}