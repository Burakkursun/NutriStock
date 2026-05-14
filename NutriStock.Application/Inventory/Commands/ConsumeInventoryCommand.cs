using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Inventory.Commands;

public class ConsumeInventoryCommand : IRequest<bool>
{
    public Guid ProductId { get; set; }
    public int Amount { get; set; }
}

public class ConsumeInventoryCommandHandler : IRequestHandler<ConsumeInventoryCommand, bool>
{
    private readonly IApplicationDbContext _context;

    public ConsumeInventoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(ConsumeInventoryCommand request, CancellationToken cancellationToken)
    {
        var stockBatches = await _context.StockBatches
            .Where(sb => sb.ProductId == request.ProductId && sb.Quantity > 0)
            .OrderBy(sb => sb.ExpirationDate)
            .ToListAsync(cancellationToken);

        var totalAvailable = stockBatches.Sum(sb => sb.Quantity);
        
        if (totalAvailable < request.Amount)
        {
            var failure = new FluentValidation.Results.ValidationFailure("Amount", "Insufficient Stock");
            throw new FluentValidation.ValidationException(new[] { failure });
        }

        decimal remainingToDeduct = request.Amount;

        foreach (var batch in stockBatches)
        {
            if (remainingToDeduct <= 0) break;

            if (batch.Quantity >= remainingToDeduct)
            {
                batch.Quantity -= remainingToDeduct;
                remainingToDeduct = 0;
            }
            else
            {
                remainingToDeduct -= batch.Quantity;
                batch.Quantity = 0;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
