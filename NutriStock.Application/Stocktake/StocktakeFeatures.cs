using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Application.Inventory.Commands; // SystemStaff
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Stocktake;

// ─────────────────────────────────────────────────────────────────
// Faz 3B — Fiziksel Sayım Oturumları.
//
// Akış: oturum aç → kalem kalem say (her kalem o anki kitap miktarını
// anlık kaydeder) → fark raporu → onayla (sayılan ≠ kitap olan ürünlere
// CountAdjust düzeltmesi uygula). Onaya kadar stok değişmez.
// ─────────────────────────────────────────────────────────────────

// ─── DTO'lar ─────────────────────────────────────────────────────────
public class StocktakeCountDto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? Barcode { get; set; }
    public string? Unit { get; set; }
    public decimal SystemQuantityAtCount { get; set; }
    public decimal CountedQuantity { get; set; }
    public decimal Variance { get; set; }
}

public class StocktakeSessionDto
{
    public Guid Id { get; set; }
    public string SessionNo { get; set; } = string.Empty;
    public string Status { get; set; } = "Open";
    public Guid? WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int CountedItems { get; set; }
    public int VarianceItems { get; set; }          // farkı sıfırdan farklı kalem sayısı
    public List<StocktakeCountDto> Counts { get; set; } = new();
}

public class StResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid? Id { get; set; }
    public static StResult Ok(string m, Guid? id = null) => new() { Success = true, Message = m, Id = id };
    public static StResult Fail(string m) => new() { Success = false, Message = m };
}

// ─── Liste ───────────────────────────────────────────────────────────
public record GetStocktakeSessionsQuery(string? Status, int Page, int PageSize) : IRequest<List<StocktakeSessionDto>>;

public class GetStocktakeSessionsQueryHandler : IRequestHandler<GetStocktakeSessionsQuery, List<StocktakeSessionDto>>
{
    private readonly IApplicationDbContext _db;
    public GetStocktakeSessionsQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<List<StocktakeSessionDto>> Handle(GetStocktakeSessionsQuery req, CancellationToken ct)
    {
        var page = req.Page < 1 ? 1 : req.Page;
        var pageSize = req.PageSize <= 0 ? 30 : Math.Min(req.PageSize, 100);

        var q = _db.StocktakeSessions.AsNoTracking().Include(s => s.Warehouse).Include(s => s.Counts).AsQueryable();
        if (!string.IsNullOrWhiteSpace(req.Status)
            && Enum.TryParse<StocktakeStatus>(req.Status, true, out var st))
            q = q.Where(s => s.Status == st);

        var rows = await q.OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return rows.Select(ToDto).ToList();
    }

    internal static StocktakeSessionDto ToDto(StocktakeSession s) => new()
    {
        Id = s.Id,
        SessionNo = s.SessionNo,
        Status = s.Status.ToString(),
        WarehouseId = s.WarehouseId,
        WarehouseName = s.Warehouse?.Name,
        Notes = s.Notes,
        CreatedAt = s.CreatedAt,
        CompletedAt = s.CompletedAt,
        CountedItems = s.Counts.Count,
        VarianceItems = s.Counts.Count(c => c.CountedQuantity != c.SystemQuantityAtCount),
    };
}

// ─── Detay ───────────────────────────────────────────────────────────
public record GetStocktakeSessionByIdQuery(Guid Id) : IRequest<StocktakeSessionDto?>;

public class GetStocktakeSessionByIdQueryHandler : IRequestHandler<GetStocktakeSessionByIdQuery, StocktakeSessionDto?>
{
    private readonly IApplicationDbContext _db;
    public GetStocktakeSessionByIdQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<StocktakeSessionDto?> Handle(GetStocktakeSessionByIdQuery req, CancellationToken ct)
    {
        var s = await _db.StocktakeSessions.AsNoTracking()
            .Include(x => x.Warehouse)
            .Include(x => x.Counts).ThenInclude(c => c.Product)
            .FirstOrDefaultAsync(x => x.Id == req.Id, ct);
        if (s == null) return null;

        var dto = GetStocktakeSessionsQueryHandler.ToDto(s);
        dto.Counts = s.Counts
            .OrderByDescending(c => c.CountedAt)
            .Select(c => new StocktakeCountDto
            {
                Id = c.Id,
                ProductId = c.ProductId,
                ProductName = c.Product?.Name,
                Barcode = c.Product?.Barcode,
                Unit = c.Product?.Unit.ToString(),
                SystemQuantityAtCount = c.SystemQuantityAtCount,
                CountedQuantity = c.CountedQuantity,
                Variance = c.Variance,
            }).ToList();
        return dto;
    }
}

// ─── Oturum aç ───────────────────────────────────────────────────────
public class CreateStocktakeSessionCommand : IRequest<StResult>
{
    public Guid? WarehouseId { get; set; }
    public string? Notes { get; set; }
}

public class CreateStocktakeSessionCommandHandler : IRequestHandler<CreateStocktakeSessionCommand, StResult>
{
    private readonly IApplicationDbContext _db;
    public CreateStocktakeSessionCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<StResult> Handle(CreateStocktakeSessionCommand req, CancellationToken ct)
    {
        var s = new StocktakeSession
        {
            SessionNo = "SAY-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"),
            Status = StocktakeStatus.Open,
            WarehouseId = req.WarehouseId,
            Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
            CreatedAt = DateTime.UtcNow,
        };
        _db.StocktakeSessions.Add(s);
        await _db.SaveChangesAsync(ct);
        return StResult.Ok("Sayım oturumu açıldı: " + s.SessionNo, s.Id);
    }
}

// ─── Kalem say (ekle/güncelle) ───────────────────────────────────────
public class UpsertStocktakeCountCommand : IRequest<StResult>
{
    public Guid SessionId { get; set; }
    public Guid? ProductId { get; set; }
    public string? Barcode { get; set; }
    public decimal CountedQuantity { get; set; }
}

public class UpsertStocktakeCountCommandHandler : IRequestHandler<UpsertStocktakeCountCommand, StResult>
{
    private readonly IApplicationDbContext _db;
    public UpsertStocktakeCountCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<StResult> Handle(UpsertStocktakeCountCommand req, CancellationToken ct)
    {
        var session = await _db.StocktakeSessions.FirstOrDefaultAsync(s => s.Id == req.SessionId, ct);
        if (session == null) return StResult.Fail("Oturum bulunamadı.");
        if (session.Status != StocktakeStatus.Open) return StResult.Fail("Sayım kapalı; kalem eklenemez.");

        Product? product = null;
        if (req.ProductId.HasValue)
            product = await _db.Products.FirstOrDefaultAsync(p => p.Id == req.ProductId.Value, ct);
        else if (!string.IsNullOrWhiteSpace(req.Barcode))
            product = await _db.Products.FirstOrDefaultAsync(p => p.Barcode == req.Barcode, ct);
        if (product == null) return StResult.Fail("Ürün bulunamadı (barkod/ID geçersiz).");

        // O anki kitap miktarı = ürünün tüm partilerinin toplamı.
        var system = await _db.StockBatches
            .Where(b => b.ProductId == product.Id)
            .SumAsync(b => (decimal?)b.Quantity, ct) ?? 0m;

        var existing = await _db.StocktakeCounts
            .FirstOrDefaultAsync(c => c.StocktakeSessionId == req.SessionId && c.ProductId == product.Id, ct);

        if (existing != null)
        {
            existing.CountedQuantity = req.CountedQuantity;
            existing.SystemQuantityAtCount = system;   // en güncel kitap
            existing.CountedAt = DateTime.UtcNow;
        }
        else
        {
            _db.StocktakeCounts.Add(new StocktakeCount
            {
                StocktakeSessionId = req.SessionId,
                ProductId = product.Id,
                SystemQuantityAtCount = system,
                CountedQuantity = req.CountedQuantity,
                CountedAt = DateTime.UtcNow,
            });
        }

        await _db.SaveChangesAsync(ct);
        var variance = req.CountedQuantity - system;
        return StResult.Ok(product.Name + " sayıldı (fark: " + (variance >= 0 ? "+" : "") + variance.ToString("0.##") + ")");
    }
}

// ─── Kalem sil ───────────────────────────────────────────────────────
public record DeleteStocktakeCountCommand(Guid SessionId, Guid CountId) : IRequest<StResult>;

public class DeleteStocktakeCountCommandHandler : IRequestHandler<DeleteStocktakeCountCommand, StResult>
{
    private readonly IApplicationDbContext _db;
    public DeleteStocktakeCountCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<StResult> Handle(DeleteStocktakeCountCommand req, CancellationToken ct)
    {
        var c = await _db.StocktakeCounts.FirstOrDefaultAsync(x => x.Id == req.CountId && x.StocktakeSessionId == req.SessionId, ct);
        if (c == null) return StResult.Fail("Kalem bulunamadı.");
        _db.StocktakeCounts.Remove(c);
        await _db.SaveChangesAsync(ct);
        return StResult.Ok("Kalem çıkarıldı.");
    }
}

// ─── Onayla → farkları stoğa uygula ──────────────────────────────────
public record CompleteStocktakeSessionCommand(Guid Id) : IRequest<StResult>;

public class CompleteStocktakeSessionCommandHandler : IRequestHandler<CompleteStocktakeSessionCommand, StResult>
{
    private readonly IApplicationDbContext _db;
    public CompleteStocktakeSessionCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<StResult> Handle(CompleteStocktakeSessionCommand req, CancellationToken ct)
    {
        var session = await _db.StocktakeSessions
            .Include(s => s.Counts).ThenInclude(c => c.Product)
            .FirstOrDefaultAsync(s => s.Id == req.Id, ct);
        if (session == null) return StResult.Fail("Oturum bulunamadı.");
        if (session.Status != StocktakeStatus.Open) return StResult.Fail("Oturum zaten kapalı.");
        if (session.Counts.Count == 0) return StResult.Fail("Sayılmış kalem yok.");

        var staffId = await SystemStaff.GetOrCreateAsync(_db, ct);
        var now = DateTime.UtcNow;
        int adjusted = 0;

        foreach (var count in session.Counts)
        {
            // Onay anındaki GERÇEK kitap miktarını taze oku (sayımdan sonra
            // stok değişmiş olabilir) — fark buna göre uygulanır.
            var batches = await _db.StockBatches
                .Where(b => b.ProductId == count.ProductId)
                .OrderBy(b => b.ExpirationDate)
                .ToListAsync(ct);
            var currentBook = batches.Sum(b => b.Quantity);
            var delta = count.CountedQuantity - currentBook;
            if (delta == 0) continue;

            var product = count.Product;
            var note = "Sayım düzeltme — " + session.SessionNo;

            if (delta > 0)
            {
                // Fazla sayıldı → en yeni partiye ekle (parti yoksa yeni parti).
                var target = batches.OrderByDescending(b => b.ReceivedDate).FirstOrDefault();
                if (target != null)
                {
                    target.Quantity += delta;
                }
                else
                {
                    // Hiç parti yok: "Genel" rafında yeni parti aç.
                    var wh = await _db.Warehouses.FirstOrDefaultAsync(ct);
                    if (wh == null) { wh = new Warehouse { Id = Guid.NewGuid(), Name = "Ana Depo", TempType = TempType.Dry }; _db.Warehouses.Add(wh); }
                    var whId = wh.Id;
                    var shelf = await _db.Shelves.FirstOrDefaultAsync(s => s.ShelfCode == "Genel" && s.WarehouseId == whId, ct);
                    if (shelf == null) { shelf = new Shelf { Id = Guid.NewGuid(), ShelfCode = "Genel", WarehouseId = wh.Id }; _db.Shelves.Add(shelf); }
                    _db.StockBatches.Add(new StockBatch
                    {
                        Id = Guid.NewGuid(), ProductId = count.ProductId, ShelfId = shelf.Id,
                        Quantity = delta, ExpirationDate = now.AddYears(2), ReceivedDate = now,
                        PurchasePrice = product?.UnitPrice ?? 0m,
                    });
                }
                _db.Transactions.Add(new Transaction
                {
                    Id = Guid.NewGuid(), ProductId = count.ProductId, StaffId = staffId,
                    Quantity = delta, TransactionType = TransactionType.IN, TransactionDate = now,
                    Reason = TransactionReason.CountAdjust, Note = note,
                    UnitPriceAtTransaction = product?.UnitPrice ?? 0m,
                });
            }
            else
            {
                // Eksik sayıldı → FIFO azalt.
                var remaining = -delta;
                foreach (var b in batches.Where(x => x.Quantity > 0).OrderBy(x => x.ExpirationDate))
                {
                    if (remaining <= 0) break;
                    var take = Math.Min(b.Quantity, remaining);
                    b.Quantity -= take; remaining -= take;
                    _db.Transactions.Add(new Transaction
                    {
                        Id = Guid.NewGuid(), ProductId = count.ProductId, StaffId = staffId,
                        Quantity = take, TransactionType = TransactionType.OUT, TransactionDate = now,
                        Reason = TransactionReason.CountAdjust, Note = note,
                        UnitPriceAtTransaction = b.PurchasePrice > 0m ? b.PurchasePrice : (product?.UnitPrice ?? 0m),
                    });
                }
            }
            adjusted++;
        }

        session.Status = StocktakeStatus.Completed;
        session.CompletedAt = now;
        await _db.SaveChangesAsync(ct);

        return StResult.Ok(adjusted == 0
            ? "Sayım onaylandı — fark yoktu, stok değişmedi."
            : "Sayım onaylandı — " + adjusted + " üründe stok düzeltildi.");
    }
}

// ─── İptal ───────────────────────────────────────────────────────────
public record CancelStocktakeSessionCommand(Guid Id) : IRequest<StResult>;

public class CancelStocktakeSessionCommandHandler : IRequestHandler<CancelStocktakeSessionCommand, StResult>
{
    private readonly IApplicationDbContext _db;
    public CancelStocktakeSessionCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<StResult> Handle(CancelStocktakeSessionCommand req, CancellationToken ct)
    {
        var s = await _db.StocktakeSessions.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
        if (s == null) return StResult.Fail("Oturum bulunamadı.");
        if (s.Status == StocktakeStatus.Completed) return StResult.Fail("Tamamlanmış oturum iptal edilemez.");
        s.Status = StocktakeStatus.Cancelled;
        await _db.SaveChangesAsync(ct);
        return StResult.Ok("Sayım oturumu iptal edildi.");
    }
}
