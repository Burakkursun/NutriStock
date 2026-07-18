using MediatR;
using NutriStock.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NutriStock.Application.Inventory.Commands
{
    // ─── Envanter düzenleme (Faz 4D) ───
    // Ürün DETAY alanlarını günceller (miktar DEĞİL — o /adjust ile değişir).
    // Yalnız gönderilen alanlar yazılır; barkod ürün anahtarı olduğu için
    // değiştirilmez. Katalog alanlarında "" göndermek alanı temizler (→ null).
    public class UpdateProductCommand : IRequest<UpdateProductResult>
    {
        public Guid ProductId { get; set; }
        public string? Name { get; set; }
        public string? Unit { get; set; }
        public decimal? UnitPrice { get; set; }
        public int? MinStockLevel { get; set; }
        public string? Category { get; set; }
        public string? Brand { get; set; }
        public string? Sku { get; set; }
        public string? Subcategory { get; set; }
        public string? MaterialType { get; set; }
        public string? Specification { get; set; }
        public string? Description { get; set; }
    }

    public class UpdateProductResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public Guid ProductId { get; set; }
    }

    public class UpdateProductCommandHandler
        : IRequestHandler<UpdateProductCommand, UpdateProductResult>
    {
        private readonly IApplicationDbContext _db;
        public UpdateProductCommandHandler(IApplicationDbContext db) => _db = db;

        public async Task<UpdateProductResult> Handle(
            UpdateProductCommand request, CancellationToken ct)
        {
            var product = await _db.Products
                .FirstOrDefaultAsync(p => p.Id == request.ProductId, ct);
            if (product == null)
                return new UpdateProductResult { Success = false, Message = "Ürün bulunamadı." };

            static string? Norm(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

            if (!string.IsNullOrWhiteSpace(request.Name))
                product.Name = request.Name.Trim();

            if (!string.IsNullOrWhiteSpace(request.Unit)
                && Enum.TryParse<NutriStock.Domain.Enums.Unit>(request.Unit, true, out var u))
                product.Unit = u;

            if (request.UnitPrice.HasValue && request.UnitPrice.Value >= 0m)
                product.UnitPrice = request.UnitPrice.Value;

            if (request.MinStockLevel.HasValue && request.MinStockLevel.Value >= 0)
                product.MinStockLevel = request.MinStockLevel.Value;

            // Katalog alanları: null gönderilirse dokunma; "" gönderilirse temizle.
            if (request.Category != null)      product.Category      = Norm(request.Category);
            if (request.Brand != null)         product.Brand         = Norm(request.Brand);
            if (request.Sku != null)           product.Sku           = Norm(request.Sku);
            if (request.Subcategory != null)   product.Subcategory   = Norm(request.Subcategory);
            if (request.MaterialType != null)  product.MaterialType  = Norm(request.MaterialType);
            if (request.Specification != null) product.Specification = Norm(request.Specification);
            if (request.Description != null)   product.Description   = Norm(request.Description);

            await _db.SaveChangesAsync(ct);
            return new UpdateProductResult
            {
                Success = true,
                Message = "Ürün güncellendi.",
                ProductId = product.Id
            };
        }
    }
}
