using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Inventory.Commands;

/// <summary>
/// Faz 1 (Sprint 1C) — ürünün ImageFileName kolonunu günceller.
/// Dosyanın kendisini controller yazar/siler (dosya sistemi WebAPI'nin
/// altyapı sorumluluğu); bu komut yalnız veritabanı gerçeğini tutar:
///   FileExtension = ".jpg"  → ImageFileName = "{id}.jpg"
///   FileExtension = null    → ImageFileName = null (fotoğraf kaldırıldı)
/// </summary>
public class SetProductImageCommand : IRequest<SetProductImageResult>
{
    public Guid ProductId { get; set; }
    public string? FileExtension { get; set; }
}

public class SetProductImageResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class SetProductImageCommandHandler : IRequestHandler<SetProductImageCommand, SetProductImageResult>
{
    private readonly IApplicationDbContext _db;

    public SetProductImageCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<SetProductImageResult> Handle(SetProductImageCommand request, CancellationToken ct)
    {
        var product = await _db.Products
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, ct);
        if (product == null)
            return new SetProductImageResult { Success = false, Message = "Ürün bulunamadı." };

        product.ImageFileName = request.FileExtension == null
            ? null
            : request.ProductId + request.FileExtension;

        await _db.SaveChangesAsync(ct);
        return new SetProductImageResult { Success = true, Message = "Güncellendi." };
    }
}
