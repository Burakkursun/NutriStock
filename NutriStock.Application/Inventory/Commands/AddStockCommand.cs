using MediatR;
using NutriStock.Domain.Entities;
using NutriStock.Application.Interfaces;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.EntityFrameworkCore;

namespace NutriStock.Application.Inventory.Commands
{
    public class AddStockCommand : IRequest<int>
    {
        public string Barcode { get; set; }
        public string Name { get; set; }
        public double Quantity { get; set; }
        public string Unit { get; set; }
        public DateTime? ExpirationDate { get; set; }
        public string Location { get; set; }

        // Sprint 3: optional per-unit price (TRY). Defaults to 0 for clients
        // that don't send it, which keeps the request body backwards-compatible.
        public decimal? UnitPrice { get; set; }
    }

    public class AddStockCommandHandler : IRequestHandler<AddStockCommand, int>
    {
        private readonly IApplicationDbContext _dbContext;

        public AddStockCommandHandler(IApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<int> Handle(AddStockCommand request, CancellationToken cancellationToken)
        {
            // Exceptions bubble to GlobalExceptionMiddleware → non-200 to client.

            Console.WriteLine($"--> API REQUEST RECEIVED: {request.Name} (Barcode: {request.Barcode}) @ {request.Location ?? "(no location)"} price={request.UnitPrice}");

            var finalLocation = string.IsNullOrWhiteSpace(request.Location)
                ? "Genel"
                : request.Location.Trim();

            // ─── Product upsert ───
            var product = await _dbContext.Products
                .FirstOrDefaultAsync(p => p.Barcode == request.Barcode, cancellationToken);

            if (product == null)
            {
                product = new Product
                {
                    Id = Guid.NewGuid(),
                    Barcode = request.Barcode,
                    Name = request.Name,
                    Location = finalLocation,
                    CreatedAt = DateTime.UtcNow,
                    Unit = Enum.TryParse<NutriStock.Domain.Enums.Unit>(request.Unit, true, out var parsedUnit)
                        ? parsedUnit
                        : NutriStock.Domain.Enums.Unit.Piece,
                    MinStockLevel = 5,
                    UnitPrice = request.UnitPrice.GetValueOrDefault(0m)
                };
                _dbContext.Products.Add(product);
            }
            else
            {
                if (product.Location != finalLocation)
                {
                    product.Location = finalLocation;
                }
                // Only overwrite UnitPrice when the caller actually sends one
                // (and it's positive). Otherwise we'd reset a previously-saved
                // price to 0 every time a user adds another batch of the same
                // product without re-entering price.
                if (request.UnitPrice.HasValue && request.UnitPrice.Value > 0m)
                {
                    product.UnitPrice = request.UnitPrice.Value;
                }
            }

            // ─── Warehouse: reuse first or create "Ana Depo" ───
            var warehouse = await _dbContext.Warehouses
                .FirstOrDefaultAsync(cancellationToken);
            if (warehouse == null)
            {
                warehouse = new Warehouse
                {
                    Id = Guid.NewGuid(),
                    Name = "Ana Depo",
                    TempType = NutriStock.Domain.Enums.TempType.Dry
                };
                _dbContext.Warehouses.Add(warehouse);
            }

            // ─── Shelf: find by code or create it ───
            var shelf = await _dbContext.Shelves
                .FirstOrDefaultAsync(s => s.ShelfCode == finalLocation, cancellationToken);
            if (shelf == null)
            {
                shelf = new Shelf
                {
                    Id = Guid.NewGuid(),
                    ShelfCode = finalLocation,
                    WarehouseId = warehouse.Id
                };
                _dbContext.Shelves.Add(shelf);
            }

            // ─── Always create a new batch (preserves FIFO + expiration) ───
            var batch = new StockBatch
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                ShelfId = shelf.Id,
                Quantity = (decimal)request.Quantity,
                ExpirationDate = request.ExpirationDate ?? DateTime.UtcNow.AddDays(30),
                ReceivedDate = DateTime.UtcNow
            };
            _dbContext.StockBatches.Add(batch);

            var result = await _dbContext.SaveChangesAsync(cancellationToken);

            Console.WriteLine($"--> API REQUEST SUCCESS: Saved {result} records.");
            return result > 0 ? 1 : 0;
        }
    }
}
