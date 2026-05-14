using FluentValidation;

namespace NutriStock.Application.Inventory.Commands;

public class AddStockCommandValidator : AbstractValidator<AddStockCommand>
{
    public AddStockCommandValidator()
    {
        // Barcode ve Ýsim olmazsa olmaz, bunlar kalsýn
        RuleFor(v => v.Barcode)
            .NotEmpty().WithMessage("Barcode is required.");

        RuleFor(v => v.Name)
            .NotEmpty().WithMessage("Product Name is required.");

        RuleFor(v => v.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be greater than zero.");

        // KRÝTÝK DÜZELTME: Location boþ gelse bile CommandHandler içinde "Genel" yapýyoruz.
        // O yüzden buradaki zorunluluðu (NotEmpty) kaldýrýyoruz.
        // RuleFor(v => v.Location).NotEmpty(); -> Bunu sildik veya yorum satýrý yaptýk.

        // KRÝTÝK DÜZELTME: Son kullanma tarihi her üründe olmayabilir (Örn: Tuz, Þeker).
        // Bu zorunluluðu kaldýrmak, mobilden tarih seçilmeyen ürünlerin eklenmesini saðlar.
        // RuleFor(v => v.ExpirationDate).NotEmpty(); -> Bunu da esnetiyoruz.
    }
}