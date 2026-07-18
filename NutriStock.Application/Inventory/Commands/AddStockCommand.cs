using MediatR;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;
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

        // ─── Faz 4C (GS1-128): parti/lot numarası ───
        // GS1 AI (10)'dan otomatik gelir ya da elle girilir. Nullable —
        // göndermeyen eski istemciler ve lot'suz ürünler için boş kalır.
        public string? LotNumber { get; set; }

        // Sprint 3: optional per-unit price (TRY). Defaults to 0 for clients
        // that don't send it, which keeps the request body backwards-compatible.
        public decimal? UnitPrice { get; set; }

        // ─── Sprint 5A addition ───
        // Optional per-unit acquisition cost. When null we fall back to UnitPrice
        // so older mobile clients still produce a non-zero Z-Report purchases row.
        public decimal? PurchasePrice { get; set; }

        // ─── Faz 1 (Sprint 1B): çoklu depo ───
        // Hedef depo. Null → ilk depo (eski istemcilerle birebir aynı davranış).
        // Dolu → Location'daki raf kodu BU deponun içinde aranır/açılır, böylece
        // iki depodaki aynı "A-1" kodu birbirine karışmaz.
        public Guid? WarehouseId { get; set; }

        // ─── Sprint 8: optional catalogue metadata ───
        // All seven are nullable; the handler only writes them when the caller
        // sends a non-empty value, which keeps the request body backwards
        // compatible with the food / V1 mobile builds.
        public string? Sku           { get; set; }
        public string? Brand         { get; set; }
        public string? Category      { get; set; }
        public string? Subcategory   { get; set; }
        public string? MaterialType  { get; set; }
        public string? Specification { get; set; }
        public string? Description   { get; set; }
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

            Console.WriteLine($"--> API REQUEST RECEIVED: {request.Name} (Barcode: {request.Barcode}) @ {request.Location ?? "(no location)"} unitPrice={request.UnitPrice} purchasePrice={request.PurchasePrice}");

            var finalLocation = string.IsNullOrWhiteSpace(request.Location)
                ? "Genel"
                : request.Location.Trim();

            // ─── Product upsert ───
            var product = await _dbContext.Products
                .FirstOrDefaultAsync(p => p.Barcode == request.Barcode, cancellationToken);

            // Sprint 8 — trim and null out empty strings so DB doesn't fill up
            // with "" values when the user leaves a field blank on the mobile form.
            static string? Normalize(string? s)
                => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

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
                    UnitPrice = request.UnitPrice.GetValueOrDefault(0m),

                    // Sprint 8 — capture the catalogue metadata once at creation;
                    // subsequent batches don't reset these values.
                    Sku           = Normalize(request.Sku),
                    Brand         = Normalize(request.Brand),
                    Category      = Normalize(request.Category),
                    Subcategory   = Normalize(request.Subcategory),
                    MaterialType  = Normalize(request.MaterialType),
                    Specification = Normalize(request.Specification),
                    Description   = Normalize(request.Description)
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

                // Sprint 8 — selectively overwrite catalogue fields. We only
                // update a field if the caller actually sent a non-empty value
                // so a partial form submission can't blank out existing data.
                var newSku           = Normalize(request.Sku);
                var newBrand         = Normalize(request.Brand);
                var newCategory      = Normalize(request.Category);
                var newSubcategory   = Normalize(request.Subcategory);
                var newMaterialType  = Normalize(request.MaterialType);
                var newSpecification = Normalize(request.Specification);
                var newDescription   = Normalize(request.Description);
                if (newSku           != null) product.Sku           = newSku;
                if (newBrand         != null) product.Brand         = newBrand;
                if (newCategory      != null) product.Category      = newCategory;
                if (newSubcategory   != null) product.Subcategory   = newSubcategory;
                if (newMaterialType  != null) product.MaterialType  = newMaterialType;
                if (newSpecification != null) product.Specification = newSpecification;
                if (newDescription   != null) product.Description   = newDescription;
            }

            // ─── Warehouse: Faz 1 — istenen depo, yoksa ilk depo/"Ana Depo" ───
            Warehouse? warehouse;
            if (request.WarehouseId.HasValue)
            {
                warehouse = await _dbContext.Warehouses
                    .FirstOrDefaultAsync(w => w.Id == request.WarehouseId.Value, cancellationToken);
                if (warehouse == null)
                    throw new ArgumentException("Seçilen depo bulunamadı.");
            }
            else
            {
                warehouse = await _dbContext.Warehouses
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
            }

            // ─── Shelf: find by code WITHIN the warehouse or create it ───
            // Faz 1: raf kodu depo içinde aranır — iki depodaki "A-1" ayrı raflardır.
            var warehouseId = warehouse.Id;
            var shelf = await _dbContext.Shelves
                .FirstOrDefaultAsync(
                    s => s.ShelfCode == finalLocation && s.WarehouseId == warehouseId,
                    cancellationToken);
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

            // ─── Resolve effective purchase price ───
            // Precedence:
            //   1. explicit PurchasePrice from request (the real cost)
            //   2. UnitPrice (legacy mobile that conflates the two)
            //   3. 0 (safe default — keeps row valid but Z-Report shows 0 spent)
            var effectivePurchasePrice = request.PurchasePrice
                ?? request.UnitPrice
                ?? 0m;

            // ─── Always create a new batch (preserves FIFO + expiration) ───
            var batch = new StockBatch
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                ShelfId = shelf.Id,
                Quantity = (decimal)request.Quantity,
                ExpirationDate = request.ExpirationDate ?? DateTime.UtcNow.AddDays(30),
                ReceivedDate = DateTime.UtcNow,
                PurchasePrice = effectivePurchasePrice,
                LotNumber = Normalize(request.LotNumber)
            };
            _dbContext.StockBatches.Add(batch);

            // ─── Audit log: write the IN transaction so the Z-Report has the data ───
            var systemStaffId = await SystemStaff.GetOrCreateAsync(_dbContext, cancellationToken);
            _dbContext.Transactions.Add(new Transaction
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                StaffId = systemStaffId,
                Quantity = (decimal)request.Quantity,
                TransactionType = TransactionType.IN,
                TransactionDate = DateTime.UtcNow,
                UnitPriceAtTransaction = effectivePurchasePrice
            });

            var result = await _dbContext.SaveChangesAsync(cancellationToken);

            Console.WriteLine($"--> API REQUEST SUCCESS: Saved {result} records.");
            return result > 0 ? 1 : 0;
        }
    }

    /// <summary>
    /// Until Sprint 5D adds real user accounts, every audit row needs *some*
    /// StaffId because the FK is non-nullable. We seed (or look up) a singleton
    /// "System" staff row on demand and reuse its Id everywhere.
    ///
    /// When login lands, the controllers will resolve the actual logged-in
    /// staff and pass that Id instead; this helper becomes the fallback used
    /// only by background jobs / migrations.
    /// </summary>
    internal static class SystemStaff
    {
        public const string FullName = "System";
        public const string Role = "System";

        public static async Task<Guid> GetOrCreateAsync(
            IApplicationDbContext db,
            CancellationToken cancellationToken)
        {
            var existing = await db.Staff
                .FirstOrDefaultAsync(s => s.FullName == FullName && s.Role == Role, cancellationToken);

            if (existing != null) return existing.Id;

            var staff = new Staff
            {
                Id = Guid.NewGuid(),
                FullName = FullName,
                Role = Role
            };
            db.Staff.Add(staff);
            // We do NOT SaveChanges here — caller's SaveChangesAsync will flush
            // the new Staff together with the Transaction row in a single tx.
            return staff.Id;
        }
    }
}
