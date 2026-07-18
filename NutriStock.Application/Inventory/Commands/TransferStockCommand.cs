using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Inventory.Commands;

/// <summary>
/// Faz 1 (Sprint 1B) — depolar/raflar arası stok transferi.
///
/// Kritik tasarım kararı: transfer, kaynak raftaki partilerden FEFO sırasıyla
/// (en yakın SKT önce) dilim dilim düşer ve HER DİLİM İÇİN hedef rafta aynı
/// SKT + alış fiyatı + geliş tarihli yeni parti açar. Yani parti kimliği
/// taşınır, kaybolmaz:
///   • SKT takibi hedef rafta da aynen sürer (FEFO bozulmaz),
///   • Z-Raporu maliyetleri değişmez (PurchasePrice dilimle birlikte gider),
///   • toplam stok değişmez (OUT + IN aynı miktar, Reason=Transfer —
///     rapor katmanı Transfer'i satış/fire saymaz).
///
/// İki Transaction yazılır (çıkış + giriş); Not alanına insan-okur güzergâh
/// eklenir. UserId damgası ApplicationDbContext.SaveChangesAsync'te otomatik.
/// </summary>
public class TransferStockCommand : IRequest<TransferResult>
{
    public Guid ProductId { get; set; }
    public Guid FromShelfId { get; set; }
    public Guid ToShelfId { get; set; }
    public decimal Quantity { get; set; }
    public string? Note { get; set; }
}

public class TransferResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public decimal Moved { get; set; }
    public string FromLabel { get; set; } = string.Empty;
    public string ToLabel { get; set; } = string.Empty;
}

public class TransferStockCommandHandler : IRequestHandler<TransferStockCommand, TransferResult>
{
    private readonly IApplicationDbContext _db;

    public TransferStockCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<TransferResult> Handle(TransferStockCommand request, CancellationToken ct)
    {
        if (request.Quantity <= 0)
            return Fail("Transfer miktarı sıfırdan büyük olmalı.");
        if (request.FromShelfId == request.ToShelfId)
            return Fail("Kaynak ve hedef raf aynı olamaz.");

        var product = await _db.Products
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, ct);
        if (product == null)
            return Fail("Ürün bulunamadı.");

        var fromShelf = await _db.Shelves.Include(s => s.Warehouse)
            .FirstOrDefaultAsync(s => s.Id == request.FromShelfId, ct);
        var toShelf = await _db.Shelves.Include(s => s.Warehouse)
            .FirstOrDefaultAsync(s => s.Id == request.ToShelfId, ct);
        if (fromShelf == null) return Fail("Kaynak raf bulunamadı.");
        if (toShelf == null) return Fail("Hedef raf bulunamadı.");

        var fromLabel = fromShelf.Warehouse.Name + " / " + fromShelf.ShelfCode;
        var toLabel = toShelf.Warehouse.Name + " / " + toShelf.ShelfCode;

        // ─── Kaynak raftaki partiler — FEFO sırasıyla ───
        var sourceBatches = await _db.StockBatches
            .Where(b => b.ProductId == request.ProductId
                     && b.ShelfId == request.FromShelfId
                     && b.Quantity > 0)
            .OrderBy(b => b.ExpirationDate)
            .ThenBy(b => b.ReceivedDate)
            .ToListAsync(ct);

        var available = sourceBatches.Sum(b => b.Quantity);
        if (available < request.Quantity)
            return Fail($"Yetersiz stok: {fromLabel} rafında {available:0.##} adet var, {request.Quantity:0.##} istendi.");

        // ─── Dilim dilim taşı ───
        var remaining = request.Quantity;
        foreach (var batch in sourceBatches)
        {
            if (remaining <= 0) break;

            var slice = Math.Min(batch.Quantity, remaining);
            batch.Quantity -= slice;
            remaining -= slice;

            _db.StockBatches.Add(new StockBatch
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                ShelfId = toShelf.Id,
                Quantity = slice,
                ExpirationDate = batch.ExpirationDate,   // parti kimliği korunur
                ReceivedDate = batch.ReceivedDate,
                PurchasePrice = batch.PurchasePrice
            });
        }

        // ─── Hareket kaydı: OUT (kaynak) + IN (hedef), Reason=Transfer ───
        var route = "Transfer: " + fromLabel + " → " + toLabel;
        var note = string.IsNullOrWhiteSpace(request.Note)
            ? route
            : route + " — " + request.Note.Trim();

        var staffId = await SystemStaff.GetOrCreateAsync(_db, ct);
        var now = DateTime.UtcNow;

        _db.Transactions.Add(new Transaction
        {
            ProductId = product.Id,
            StaffId = staffId,
            Quantity = request.Quantity,
            TransactionType = TransactionType.OUT,
            TransactionDate = now,
            Reason = TransactionReason.Transfer,
            Note = note,
            UnitPriceAtTransaction = product.UnitPrice,
            DestinationZone = toLabel
        });
        _db.Transactions.Add(new Transaction
        {
            ProductId = product.Id,
            StaffId = staffId,
            Quantity = request.Quantity,
            TransactionType = TransactionType.IN,
            TransactionDate = now,
            Reason = TransactionReason.Transfer,
            Note = note,
            UnitPriceAtTransaction = product.UnitPrice
        });

        await _db.SaveChangesAsync(ct);

        return new TransferResult
        {
            Success = true,
            Message = $"{request.Quantity:0.##} {product.Unit} taşındı: {fromLabel} → {toLabel}",
            Moved = request.Quantity,
            FromLabel = fromLabel,
            ToLabel = toLabel
        };
    }

    private static TransferResult Fail(string message) =>
        new() { Success = false, Message = message };
}
