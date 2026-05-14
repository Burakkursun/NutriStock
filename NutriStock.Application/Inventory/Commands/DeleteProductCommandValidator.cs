using FluentValidation;

namespace NutriStock.Application.Inventory.Commands;

public class DeleteProductCommandValidator : AbstractValidator<DeleteProductCommand>
{
    public DeleteProductCommandValidator()
    {
        RuleFor(v => v.ProductId)
            .NotEmpty().WithMessage("ProductId is required.");
    }
}
