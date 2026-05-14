using FluentValidation;

namespace NutriStock.Application.Inventory.Commands;

public class ConsumeInventoryCommandValidator : AbstractValidator<ConsumeInventoryCommand>
{
    public ConsumeInventoryCommandValidator()
    {
        RuleFor(v => v.ProductId).NotEmpty().WithMessage("ProductId is required.");
        RuleFor(v => v.Amount).GreaterThan(0).WithMessage("Amount must be greater than zero.");
    }
}
