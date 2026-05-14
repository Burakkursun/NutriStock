using FluentValidation;

namespace NutriStock.Application.Inventory.Commands;

public class UpdateStockQuantityCommandValidator
    : AbstractValidator<UpdateStockQuantityCommand>
{
    public UpdateStockQuantityCommandValidator()
    {
        RuleFor(v => v.ProductId)
            .NotEmpty().WithMessage("ProductId is required.");

        // We intentionally allow Delta = 0 (no-op, returns current total) so
        // the mobile UI can use the same endpoint to refetch a single product.
        // Reject NaN-like values though.
        RuleFor(v => v.Delta)
            .Must(d => !decimal.Equals(d, decimal.MinValue))
            .WithMessage("Delta must be a valid number.");
    }
}
