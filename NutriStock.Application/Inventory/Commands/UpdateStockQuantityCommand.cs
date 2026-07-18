using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Inventory.Commands;

/// <summary>
/// Adjusts a product's total on-hand stock by a delta amount.
///
///   • Positive Delta  → adds the delta to the most-recently received batch
///                       (so new stock keeps its own ExpirationDate when present),
///                       and writes a single Transaction IN row for the delta.
///   • Negative Delta  → FIFO-deducts from the earliest-expiring batches first,
///                       clamping at zero, and writes ONE Transaction OUT row
///                       per batch touched (so the Z-Report can sum accurate
///                       cost-of-goods-consumed using each batch's PurchasePrice).
///
/// Returns the new TotalQuantity for the product so the mobile UI can update
/// optimistically without a full re-fetch.
/// </summary>
public class UpdateStockQuantityCommand : IRequest<UpdateStockQuantityResult>
{
    public Guid ProductId { get; set; }
    public decimal Delta { get; set; }

    // ─── Sprint 6 additions ───
    // Reason: why is this adjustment happening? Sale / Return / Waste / …
    // Defaults to Sale for negative deltas and Initial for positive ones
    // when the caller does not specify a value (preserves backwards
    // compatibility with the old +1 / -1 buttons).
    public TransactionReason? Reason { get; set; }

    // Optional free-text annotation persisted on every Transaction row
    // produced by this command (typically one row for +, one-or-more rows
    // for negative FIFO consumption). Capped at 500 chars by the DB.
    public string? Note { get; set; }

    // ─── Sprint 11 — Stok Çıkış kim/nereye/kim için (optional) ───
    // Same fields the mekanik firm tracks on Excel "Stok Çıkış": who took
    // the goods, who requested them, and which zone they ended up in.
    // Persisted on every Transaction row this command produces.
    public string? Recipient       { get; set; }
    public string? Requester       { get; set; }
    public string? DestinationZone { get; set; }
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

        // Resolve product so we have a sane price fallback for OUT rows whose
        // batch has PurchasePrice=0 (legacy data from before Sprint 5A).
        var product = await _db.Products
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        // System staff is the audit-trail owner until Sprint 5D introduces login.
        var systemStaffId = await SystemStaff.GetOrCreateAsync(_db, cancellationToken);

        // ─── Sprint 6: default reason if caller did not specify ───
        // Positive delta → Initial / restock-style entry.
        // Negative delta → Sale (the most common case).
        var resolvedReason = request.Reason
            ?? (request.Delta >= 0 ? TransactionReason.Initial : TransactionReason.Sale);

        if (request.Delta > 0)
        {
            // Add to the newest batch — that's the one a user has most recently
            // physically put on the shelf, so it's the natural target for "+1".
            var newest = batches
                .OrderByDescending(b => b.ReceivedDate)
                .First();
            newest.Quantity += request.Delta;

            // Audit: positive adjustment recorded at the newest batch's price.
            // If the batch's PurchasePrice is 0 (legacy row) we fall back to
            // the product's UnitPrice so the row still has a non-zero value.
            var unitPrice = newest.PurchasePrice > 0m
                ? newest.PurchasePrice
                : (product?.UnitPrice ?? 0m);

            _db.Transactions.Add(new Transaction
            {
                Id = Guid.NewGuid(),
                ProductId = request.ProductId,
                StaffId = systemStaffId,
                Quantity = request.Delta,
                TransactionType = TransactionType.IN,
                TransactionDate = DateTime.UtcNow,
                UnitPriceAtTransaction = unitPrice,
                Reason = resolvedReason,
                Note = request.Note,
                Recipient       = request.Recipient,
                Requester       = request.Requester,
                DestinationZone = request.DestinationZone
            });
        }
        else if (request.Delta < 0)
        {
            // FIFO-deduct: consume the earliest-expiring batch first, then move
            // to the next batch if the remainder is still negative. Each batch
            // touched gets its own Transaction OUT row so the per-batch
            // PurchasePrice is preserved in the audit log — critical for the
            // Z-Report's cost-of-goods-consumed column.
            var remaining = -request.Delta;
            foreach (var batch in batches.Where(b => b.Quantity > 0)
                                         .OrderBy(b => b.ExpirationDate))
            {
                if (remaining <= 0) break;

                var take = Math.Min(batch.Quantity, remaining);
                batch.Quantity -= take;
                remaining -= take;

                var unitPrice = batch.PurchasePrice > 0m
                    ? batch.PurchasePrice
                    : (product?.UnitPrice ?? 0m);

                _db.Transactions.Add(new Transaction
                {
                    Id = Guid.NewGuid(),
                    ProductId = request.ProductId,
                    StaffId = systemStaffId,
                    Quantity = take,
                    TransactionType = TransactionType.OUT,
                    TransactionDate = DateTime.UtcNow,
                    UnitPriceAtTransaction = unitPrice,
                    Reason = resolvedReason,
                    Note = request.Note,
                    Recipient       = request.Recipient,
                    Requester       = request.Requester,
                    DestinationZone = request.DestinationZone
                });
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
