using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Transactions.Commands;

public record WithdrawStockCommand(Guid ProductId, Guid StaffId, decimal Quantity) : IRequest<bool>;

public class WithdrawStockCommandHandler : IRequestHandler<WithdrawStockCommand, bool>
{
    private readonly IApplicationDbContext _context;

    public WithdrawStockCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(WithdrawStockCommand request, CancellationToken cancellationToken)
    {
        var product = await _context.Products.FindAsync(new object[] { request.ProductId }, cancellationToken);
        if (product == null) throw new Exception("Product not found.");

        var staff = await _context.Staff.FindAsync(new object[] { request.StaffId }, cancellationToken);
        if (staff == null) throw new Exception("Staff not found.");

        var stockBatches = await _context.StockBatches
            .Where(sb => sb.ProductId == request.ProductId && sb.Quantity > 0)
            .OrderBy(sb => sb.ExpirationDate)
            .ToListAsync(cancellationToken);

        var totalAvailable = stockBatches.Sum(sb => sb.Quantity);
        if (totalAvailable < request.Quantity)
            throw new Exception("Insufficient stock.");

        decimal remainingToWithdraw = request.Quantity;

        foreach (var batch in stockBatches)
        {
            if (remainingToWithdraw <= 0) break;

            if (batch.Quantity >= remainingToWithdraw)
            {
                batch.Quantity -= remainingToWithdraw;
                remainingToWithdraw = 0;
            }
            else
            {
                remainingToWithdraw -= batch.Quantity;
                batch.Quantity = 0;
            }
        }

        var transaction = new Transaction
        {
            ProductId = request.ProductId,
            StaffId = request.StaffId,
            Quantity = request.Quantity,
            TransactionType = TransactionType.OUT,
            TransactionDate = DateTime.UtcNow
        };

        _context.Transactions.Add(transaction);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
