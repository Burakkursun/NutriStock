using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Categories;

// ─────────────────────────────────────────────────────────────────
// Faz 1 (Sprint 1C) — kategori yönetimi.
//
// Bilinçli tasarım: Product.Category serbest metin OLARAK KALIR (573
// üründe dolu; ayrı tabloya migrate etmek Excel içe aktarma akışını ve
// eski istemcileri kırardı). "Yönetim" katmanı bunun üstüne oturur:
//   • Listele  — distinct kategori + ürün sayısı
//   • Yeniden adlandır — toplu UPDATE; hedef ad mevcutsa bu bir BİRLEŞTİRME
//   • Temizle  — kategorideki ürünlerin Category alanını boşaltır
// Böylece "BOYA", "boya", "Boyalar" dağınıklığı tek ekrandan toparlanır.
// ─────────────────────────────────────────────────────────────────

public class CategoryDto
{
    public string Name { get; set; } = string.Empty;
    public int ProductCount { get; set; }
}

public class CategoryMutationResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int AffectedProducts { get; set; }
}

// ─── Listele ────────────────────────────────────────────────────────
public record GetCategoriesQuery : IRequest<List<CategoryDto>>;

public class GetCategoriesQueryHandler : IRequestHandler<GetCategoriesQuery, List<CategoryDto>>
{
    private readonly IApplicationDbContext _db;
    public GetCategoriesQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<List<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken ct)
    {
        return await _db.Products
            .AsNoTracking()
            .Where(p => p.Category != null && p.Category != "")
            .GroupBy(p => p.Category!)
            .Select(g => new CategoryDto { Name = g.Key, ProductCount = g.Count() })
            .OrderByDescending(c => c.ProductCount)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);
    }
}

// ─── Yeniden adlandır / birleştir ───────────────────────────────────
public class RenameCategoryCommand : IRequest<CategoryMutationResult>
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
}

public class RenameCategoryCommandHandler : IRequestHandler<RenameCategoryCommand, CategoryMutationResult>
{
    private readonly IApplicationDbContext _db;
    public RenameCategoryCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<CategoryMutationResult> Handle(RenameCategoryCommand request, CancellationToken ct)
    {
        var from = (request.From ?? string.Empty).Trim();
        var to = (request.To ?? string.Empty).Trim();

        if (from.Length == 0 || to.Length == 0)
            return new CategoryMutationResult { Success = false, Message = "Kaynak ve hedef kategori adı zorunlu." };
        if (string.Equals(from, to, StringComparison.Ordinal))
            return new CategoryMutationResult { Success = false, Message = "Kaynak ve hedef aynı." };
        if (to.Length > 128)
            return new CategoryMutationResult { Success = false, Message = "Kategori adı en fazla 128 karakter." };

        var products = await _db.Products
            .Where(p => p.Category == from)
            .ToListAsync(ct);

        if (products.Count == 0)
            return new CategoryMutationResult { Success = false, Message = $"'{from}' kategorisinde ürün yok." };

        // Hedef zaten varsa bu bir birleştirme — mesajda söylenir.
        var targetExists = await _db.Products.AnyAsync(p => p.Category == to, ct);

        foreach (var p in products)
            p.Category = to;

        await _db.SaveChangesAsync(ct);

        return new CategoryMutationResult
        {
            Success = true,
            AffectedProducts = products.Count,
            Message = targetExists
                ? $"{products.Count} ürün '{to}' kategorisiyle birleştirildi."
                : $"{products.Count} ürün '{to}' olarak yeniden adlandırıldı."
        };
    }
}

// ─── Temizle (kategoriyi ürünlerden kaldır) ─────────────────────────
public class ClearCategoryCommand : IRequest<CategoryMutationResult>
{
    public string Name { get; set; } = string.Empty;
}

public class ClearCategoryCommandHandler : IRequestHandler<ClearCategoryCommand, CategoryMutationResult>
{
    private readonly IApplicationDbContext _db;
    public ClearCategoryCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<CategoryMutationResult> Handle(ClearCategoryCommand request, CancellationToken ct)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length == 0)
            return new CategoryMutationResult { Success = false, Message = "Kategori adı zorunlu." };

        var products = await _db.Products
            .Where(p => p.Category == name)
            .ToListAsync(ct);

        if (products.Count == 0)
            return new CategoryMutationResult { Success = false, Message = $"'{name}' kategorisinde ürün yok." };

        foreach (var p in products)
            p.Category = null;

        await _db.SaveChangesAsync(ct);

        return new CategoryMutationResult
        {
            Success = true,
            AffectedProducts = products.Count,
            Message = $"'{name}' kaldırıldı — {products.Count} ürün kategorisiz bırakıldı."
        };
    }
}
