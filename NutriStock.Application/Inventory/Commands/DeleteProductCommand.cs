using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Inventory.Commands;

/// <summary>
/// Soft-deletes a product by zeroing every related StockBatch.Quantity.
///
/// Why soft, not hard?
///   1. Audit trail — ExpirationDate / ReceivedDate / Shelf history is
///      preserved so you can answer "what used to live here" months later.
///   2. Foreign-key safety — Transactions or future tables that reference
///      ProductId aren't broken.
///   3. Reversible — restocking via AddStockCommand resurrects the product
///      with a fresh batch and the existing Product row.
///
/// On the read side, GetInventoryQuery treats batches with Quantity == 0 as
/// invisible (NearestExpiration / ShelfCode mapping already filters them out)
/// so the soft-deleted product naturally falls off the inventory list.
/// </summary>
public class DeleteProductCommand : IRequest<DeleteProductResult>
{
    public Guid ProductId { get; set; }
}

public class DeleteProductResult
{
    public bool Success { get; set; }
    public Guid ProductId { get; set; }
    public int BatchesZeroed { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class DeleteProductCommandHandler
    : IRequestHandler<DeleteProductCommand, DeleteProductResult>
{
    private readonly IApplicationDbContext _db;

    public DeleteProductCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<DeleteProductResult> Handle(
        DeleteProductCommand request,
        CancellationToken cancellationToken)
    {
        var product = await _db.Products
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        if (product == null)
        {
            return new DeleteProductResult
            {
                Success = false,
                ProductId = request.ProductId,
                BatchesZeroed = 0,
                Message = "Ürün bulunamadı."
            };
        }

        var batches = await _db.StockBatches
            .Where(b => b.ProductId == request.ProductId && b.Quantity > 0)
            .ToListAsync(cancellationToken);

        foreach (var b in batches)
        {
            b.Quantity = 0m;
        }

        await _db.SaveChangesAsync(cancellationToken);

        return new DeleteProductResult
        {
            Success = true,
            ProductId = request.ProductId,
            BatchesZeroed = batches.Count,
            Message = batches.Count == 0
                ? "Ürün zaten boş — değişiklik yapılmadı."
                : $"{batches.Count} parti sıfırlandı."
        };
    }
}
