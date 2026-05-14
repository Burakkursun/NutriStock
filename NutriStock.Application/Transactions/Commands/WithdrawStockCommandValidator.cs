using FluentValidation;

namespace NutriStock.Application.Transactions.Commands;

public class WithdrawStockCommandValidator : AbstractValidator<WithdrawStockCommand>
{
    public WithdrawStockCommandValidator()
    {
        RuleFor(v => v.ProductId).NotEmpty().WithMessage("ProductId is required.");
        RuleFor(v => v.StaffId).NotEmpty().WithMessage("StaffId is required.");
        RuleFor(v => v.Quantity).GreaterThan(0).WithMessage("Quantity must be greater than zero.");
    }
}
