using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Warehouses;

// ─────────────────────────────────────────────────────────────────
// Faz 1 (Sprint 1B) — depo/raf yazma yüzeyi.
//
// Ortak sonuç tipi: MutationResult. Silme kuralı bilinçli olarak katı:
// içinde TEK BİR parti kaydı bile (miktarı 0 olsa dahi) bulunan raf
// silinemez — geçmiş hareketlerin fiziksel adresi kaybolmasın. Raf/depo
// yanlış açıldıysa boşken silinir; doluysa önce transfer edilir.
// ─────────────────────────────────────────────────────────────────

public class MutationResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid? Id { get; set; }

    public static MutationResult Ok(string message, Guid? id = null) =>
        new() { Success = true, Message = message, Id = id };
    public static MutationResult Fail(string message) =>
        new() { Success = false, Message = message };
}

// ─── Depo oluştur ───────────────────────────────────────────────────
public class CreateWarehouseCommand : IRequest<MutationResult>
{
    public string Name { get; set; } = string.Empty;
    public string TempType { get; set; } = "Dry";   // "Cold" | "Dry" | "Frozen"
}

public class CreateWarehouseCommandHandler : IRequestHandler<CreateWarehouseCommand, MutationResult>
{
    private readonly IApplicationDbContext _db;
    public CreateWarehouseCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<MutationResult> Handle(CreateWarehouseCommand request, CancellationToken ct)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length < 2)
            return MutationResult.Fail("Depo adı en az 2 karakter olmalı.");

        var exists = await _db.Warehouses.AnyAsync(w => w.Name.ToLower() == name.ToLower(), ct);
        if (exists)
            return MutationResult.Fail("Bu isimde bir depo zaten var.");

        if (!Enum.TryParse<TempType>(request.TempType, true, out var temp))
            temp = TempType.Dry;

        var warehouse = new Warehouse { Id = Guid.NewGuid(), Name = name, TempType = temp };
        _db.Warehouses.Add(warehouse);
        await _db.SaveChangesAsync(ct);

        return MutationResult.Ok("Depo oluşturuldu: " + name, warehouse.Id);
    }
}

// ─── Depo güncelle ──────────────────────────────────────────────────
public class UpdateWarehouseCommand : IRequest<MutationResult>
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? TempType { get; set; }
}

public class UpdateWarehouseCommandHandler : IRequestHandler<UpdateWarehouseCommand, MutationResult>
{
    private readonly IApplicationDbContext _db;
    public UpdateWarehouseCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<MutationResult> Handle(UpdateWarehouseCommand request, CancellationToken ct)
    {
        var warehouse = await _db.Warehouses.FirstOrDefaultAsync(w => w.Id == request.Id, ct);
        if (warehouse == null)
            return MutationResult.Fail("Depo bulunamadı.");

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var name = request.Name.Trim();
            var taken = await _db.Warehouses
                .AnyAsync(w => w.Id != request.Id && w.Name.ToLower() == name.ToLower(), ct);
            if (taken)
                return MutationResult.Fail("Bu isimde başka bir depo var.");
            warehouse.Name = name;
        }

        if (!string.IsNullOrWhiteSpace(request.TempType)
            && Enum.TryParse<TempType>(request.TempType, true, out var temp))
        {
            warehouse.TempType = temp;
        }

        await _db.SaveChangesAsync(ct);
        return MutationResult.Ok("Depo güncellendi.");
    }
}

// ─── Depo sil (yalnız boşken) ───────────────────────────────────────
public record DeleteWarehouseCommand(Guid Id) : IRequest<MutationResult>;

public class DeleteWarehouseCommandHandler : IRequestHandler<DeleteWarehouseCommand, MutationResult>
{
    private readonly IApplicationDbContext _db;
    public DeleteWarehouseCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<MutationResult> Handle(DeleteWarehouseCommand request, CancellationToken ct)
    {
        var warehouse = await _db.Warehouses.FirstOrDefaultAsync(w => w.Id == request.Id, ct);
        if (warehouse == null)
            return MutationResult.Fail("Depo bulunamadı.");

        var warehouseCount = await _db.Warehouses.CountAsync(ct);
        if (warehouseCount <= 1)
            return MutationResult.Fail("Sistemdeki son depo silinemez.");

        var hasShelves = await _db.Shelves.AnyAsync(s => s.WarehouseId == request.Id, ct);
        if (hasShelves)
            return MutationResult.Fail("Depoda raf tanımlı. Önce rafları silin veya taşıyın.");

        _db.Warehouses.Remove(warehouse);
        await _db.SaveChangesAsync(ct);
        return MutationResult.Ok("Depo silindi.");
    }
}

// ─── Raf oluştur ────────────────────────────────────────────────────
public class CreateShelfCommand : IRequest<MutationResult>
{
    public Guid WarehouseId { get; set; }
    public string ShelfCode { get; set; } = string.Empty;
}

public class CreateShelfCommandHandler : IRequestHandler<CreateShelfCommand, MutationResult>
{
    private readonly IApplicationDbContext _db;
    public CreateShelfCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<MutationResult> Handle(CreateShelfCommand request, CancellationToken ct)
    {
        var code = (request.ShelfCode ?? string.Empty).Trim();
        if (code.Length < 1)
            return MutationResult.Fail("Raf kodu boş olamaz.");

        var warehouse = await _db.Warehouses.FirstOrDefaultAsync(w => w.Id == request.WarehouseId, ct);
        if (warehouse == null)
            return MutationResult.Fail("Depo bulunamadı.");

        // Raf kodu depo İÇİNDE benzersizdir; farklı depolarda aynı kod
        // (her depoda bir "A-1") tamamen normaldir.
        var exists = await _db.Shelves.AnyAsync(
            s => s.WarehouseId == request.WarehouseId && s.ShelfCode.ToLower() == code.ToLower(), ct);
        if (exists)
            return MutationResult.Fail("Bu depoda aynı kodlu raf zaten var.");

        var shelf = new Shelf { Id = Guid.NewGuid(), ShelfCode = code, WarehouseId = warehouse.Id };
        _db.Shelves.Add(shelf);
        await _db.SaveChangesAsync(ct);

        return MutationResult.Ok("Raf eklendi: " + code, shelf.Id);
    }
}

// ─── Raf sil (yalnız hiç parti kaydı yoksa) ─────────────────────────
public record DeleteShelfCommand(Guid ShelfId) : IRequest<MutationResult>;

public class DeleteShelfCommandHandler : IRequestHandler<DeleteShelfCommand, MutationResult>
{
    private readonly IApplicationDbContext _db;
    public DeleteShelfCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<MutationResult> Handle(DeleteShelfCommand request, CancellationToken ct)
    {
        var shelf = await _db.Shelves.FirstOrDefaultAsync(s => s.Id == request.ShelfId, ct);
        if (shelf == null)
            return MutationResult.Fail("Raf bulunamadı.");

        var hasBatches = await _db.StockBatches.AnyAsync(b => b.ShelfId == request.ShelfId, ct);
        if (hasBatches)
            return MutationResult.Fail(
                "Bu rafa bağlı stok kaydı var (geçmiş dahil). Önce stoğu başka rafa transfer edin.");

        _db.Shelves.Remove(shelf);
        await _db.SaveChangesAsync(ct);
        return MutationResult.Ok("Raf silindi.");
    }
}
