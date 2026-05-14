using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Inventory.Commands;

/// <summary>
/// Adjusts a product's total on-hand stock by a delta amount.
///
///   • Positive Delta  → adds the delta to the most-recently received batch
///                       (so new stock keeps its own ExpirationDate when present).
///   • Negative Delta  → FIFO-deducts from the earliest-expiring batches first,
///                       clamping at zero. This matches food-safety practice:
///                       you consume what's about to expire before anything else.
///
/// Returns the new TotalQuantity for the product so the mobile UI can update
/// optimistically without a full re-fetch.
/// </summary>
public class UpdateStockQuantityCommand : IRequest<UpdateStockQuantityResult>
{
    public Guid ProductId { get; set; }
    public decimal Delta { get; set; }
}

public class UpdateStockQuantityResult
{
    public bool Success { get; set; }
    public Guid ProductId { get; set; }
    public decimal NewTotal { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class UpdateStockQuantityCommandHandler
    : IRequestHandler<UpdateStockQuantityCommand, UpdateStockQuantityResult>
{
    private readonly IApplicationDbContext _db;

    public UpdateStockQuantityCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<UpdateStockQuantityResult> Handle(
        UpdateStockQuantityCommand request,
        CancellationToken cancellationToken)
    {
        var batches = await _db.StockBatches
            .Where(b => b.ProductId == request.ProductId)
            .OrderBy(b => b.ExpirationDate)
            .ToListAsync(cancellationToken);

        if (batches.Count == 0)
        {
            return new UpdateStockQuantityResult
            {
                Success = false,
                ProductId = request.ProductId,
                NewTotal = 0m,
                Message = "Bu ürün için stok kaydı yok."
            };
        }

        if (request.Delta > 0)
        {
            // Add to the newest batch — that's the one a user has most recently
            // physically put on the shelf, so it's the natural target for "+1".
            var newest = batches
                .OrderByDescending(b => b.ReceivedDate)
                .First();
            newest.Quantity += request.Delta;
        }
        else if (request.Delta < 0)
        {
            // FIFO-deduct: consume the earliest-expiring batch first, then move
            // to the next batch if the remainder is still negative.
            var remaining = -request.Delta;
            foreach (var batch in batches.Where(b => b.Quantity > 0)
                                         .OrderBy(b => b.ExpirationDate))
            {
                if (remaining <= 0) break;

                var take = Math.Min(batch.Quantity, remaining);
                batch.Quantity -= take;
                remaining -= take;
            }
            // If remaining > 0 here, the user tried to remove more than exists.
            // We silently clamp at zero rather than rejecting — the user can
            // see the new total and adjust if they had a counting error.
        }
        // Delta == 0 is a no-op; we still SaveChanges so the call is idempotent.

        await _db.SaveChangesAsync(cancellationToken);

        var newTotal = batches.Sum(b => b.Quantity);

        return new UpdateStockQuantityResult
        {
            Success = true,
            ProductId = request.ProductId,
            NewTotal = newTotal,
            Message = $"Yeni toplam: {newTotal}"
        };
    }
}
