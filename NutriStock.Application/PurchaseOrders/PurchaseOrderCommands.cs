using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.PurchaseOrders;

// ─────────────────────────────────────────────────────────────────
// Faz 3A — satın alma siparişi yazma yüzeyi.
//
// Kritik ilke: PO oluşturmak/göndermek STOĞU DEĞİŞTİRMEZ. Yalnız MAL KABUL
// (ReceivePurchaseOrderCommand) gerçek StockBatch + IN Transaction yazar.
// Böylece "sipariş verdik ama mal gelmedi" ile "mal geldi" birbirine karışmaz.
// ─────────────────────────────────────────────────────────────────

public class PoResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid? Id { get; set; }
    public static PoResult Ok(string m, Guid? id = null) => new() { Success = true, Message = m, Id = id };
    public static PoResult Fail(string m) => new() { Success = false, Message = m };
}

// ─── Oluştur ─────────────────────────────────────────────────────────
public class CreatePurchaseOrderLineInput
{
    public Guid? ProductId { get; set; }
    public string? Barcode { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? ShelfCode { get; set; }
    public string? Note { get; set; }
}

public class CreatePurchaseOrderCommand : IRequest<PoResult>
{
    public string? OrderNo { get; set; }
    public Guid? PartyId { get; set; }
    public DateTime? ExpectedDate { get; set; }
    public string? Notes { get; set; }
    public List<CreatePurchaseOrderLineInput> Lines { get; set; } = new();
}

public class CreatePurchaseOrderCommandHandler : IRequestHandler<CreatePurchaseOrderCommand, PoResult>
{
    private readonly IApplicationDbContext _db;
    public CreatePurchaseOrderCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<PoResult> Handle(CreatePurchaseOrderCommand req, CancellationToken ct)
    {
        if (req.Lines == null || req.Lines.Count == 0)
            return PoResult.Fail("Siparişte en az bir kalem olmalı.");

        var po = new PurchaseOrder
        {
            OrderNo = string.IsNullOrWhiteSpace(req.OrderNo)
                ? "SAS-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")
                : req.OrderNo.Trim(),
            PartyId = req.PartyId,
            ExpectedDate = req.ExpectedDate,
            Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
            Status = PurchaseOrderStatus.Draft,
            OrderDate = DateTime.UtcNow,
        };

        decimal total = 0;
        foreach (var li in req.Lines)
        {
            if (li.Quantity <= 0) continue;

            Product? product = null;
            if (li.ProductId.HasValue)
                product = await _db.Products.FirstOrDefaultAsync(p => p.Id == li.ProductId.Value, ct);
            else if (!string.IsNullOrWhiteSpace(li.Barcode))
                product = await _db.Products.FirstOrDefaultAsync(p => p.Barcode == li.Barcode, ct);
            if (product == null)
                return PoResult.Fail("Kalem için ürün bulunamadı (barkod/ID geçersiz).");

            po.Lines.Add(new PurchaseOrderLine
            {
                ProductId = product.Id,
                Quantity = li.Quantity,
                UnitPrice = li.UnitPrice,
                ShelfCode = string.IsNullOrWhiteSpace(li.ShelfCode) ? null : li.ShelfCode.Trim(),
                Note = string.IsNullOrWhiteSpace(li.Note) ? null : li.Note.Trim(),
                ReceivedQuantity = 0,
            });
            total += li.Quantity * li.UnitPrice;
        }

        if (po.Lines.Count == 0)
            return PoResult.Fail("Geçerli kalem yok (miktarlar 0'dan büyük olmalı).");

        po.TotalAmount = total;
        _db.PurchaseOrders.Add(po);
        await _db.SaveChangesAsync(ct);
        return PoResult.Ok("Satın alma siparişi oluşturuldu: " + po.OrderNo, po.Id);
    }
}

// ─── Durum değiştir (Taslak↔Gönderildi) ──────────────────────────────
public class UpdatePurchaseOrderStatusCommand : IRequest<PoResult>
{
    public Guid Id { get; set; }
    public string Status { get; set; } = string.Empty;   // "Sent" | "Draft"
}

public class UpdatePurchaseOrderStatusCommandHandler : IRequestHandler<UpdatePurchaseOrderStatusCommand, PoResult>
{
    private readonly IApplicationDbContext _db;
    public UpdatePurchaseOrderStatusCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<PoResult> Handle(UpdatePurchaseOrderStatusCommand req, CancellationToken ct)
    {
        var po = await _db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == req.Id, ct);
        if (po == null) return PoResult.Fail("Sipariş bulunamadı.");

        if (!Enum.TryParse<PurchaseOrderStatus>(req.Status, true, out var target))
            return PoResult.Fail("Geçersiz durum.");

        // Sadece elle yapılabilecek geçişlere izin ver: Draft↔Sent.
        // Kısmi/Tam/İptal durumları mal kabul veya iptal komutundan çıkar.
        var allowed =
            (po.Status == PurchaseOrderStatus.Draft && target == PurchaseOrderStatus.Sent) ||
            (po.Status == PurchaseOrderStatus.Sent && target == PurchaseOrderStatus.Draft);
        if (!allowed)
            return PoResult.Fail($"'{po.Status}' durumundan '{target}' durumuna elle geçilemez.");

        po.Status = target;
        await _db.SaveChangesAsync(ct);
        return PoResult.Ok("Durum güncellendi: " + target);
    }
}

// ─── Mal kabul (kısmi veya tam) → GERÇEK STOK ────────────────────────
public class ReceivePurchaseOrderLineInput
{
    public Guid LineId { get; set; }
    public decimal ReceiveQuantity { get; set; }
    public DateTime? ExpirationDate { get; set; }
}

public class ReceivePurchaseOrderCommand : IRequest<PoResult>
{
    public Guid Id { get; set; }
    public List<ReceivePurchaseOrderLineInput> Lines { get; set; } = new();
}

public class ReceivePurchaseOrderCommandHandler : IRequestHandler<ReceivePurchaseOrderCommand, PoResult>
{
    private readonly IApplicationDbContext _db;
    public ReceivePurchaseOrderCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<PoResult> Handle(ReceivePurchaseOrderCommand req, CancellationToken ct)
    {
        var po = await _db.PurchaseOrders
            .Include(p => p.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(p => p.Id == req.Id, ct);
        if (po == null) return PoResult.Fail("Sipariş bulunamadı.");
        if (po.Status == PurchaseOrderStatus.Cancelled)
            return PoResult.Fail("İptal edilmiş sipariş için mal kabul yapılamaz.");
        if (po.Status == PurchaseOrderStatus.Received)
            return PoResult.Fail("Sipariş zaten tamamen teslim alınmış.");
        if (req.Lines == null || req.Lines.Count == 0)
            return PoResult.Fail("Teslim alınacak kalem belirtilmedi.");

        // Ortak depo: ilk depo (yoksa "Ana Depo" — AddStock ile aynı mantık).
        var warehouse = await _db.Warehouses.FirstOrDefaultAsync(ct);
        if (warehouse == null)
        {
            warehouse = new Warehouse { Id = Guid.NewGuid(), Name = "Ana Depo", TempType = TempType.Dry };
            _db.Warehouses.Add(warehouse);
        }

        var staffId = await Inventory.Commands.SystemStaff.GetOrCreateAsync(_db, ct);
        var now = DateTime.UtcNow;
        decimal receivedTotal = 0;

        foreach (var input in req.Lines)
        {
            if (input.ReceiveQuantity <= 0) continue;
            var line = po.Lines.FirstOrDefault(l => l.Id == input.LineId);
            if (line == null)
                return PoResult.Fail("Kalem bulunamadı.");

            var canReceive = line.Remaining;
            if (input.ReceiveQuantity > canReceive)
                return PoResult.Fail(
                    $"'{line.Product?.Name}' için kalan {canReceive:0.##}, {input.ReceiveQuantity:0.##} teslim alınamaz.");

            // Raf: satırdaki kod (yoksa "Genel"), depo içinde bul/oluştur.
            var shelfCode = string.IsNullOrWhiteSpace(line.ShelfCode) ? "Genel" : line.ShelfCode.Trim();
            var whId = warehouse.Id;
            var shelf = await _db.Shelves
                .FirstOrDefaultAsync(s => s.ShelfCode == shelfCode && s.WarehouseId == whId, ct);
            if (shelf == null)
            {
                shelf = new Shelf { Id = Guid.NewGuid(), ShelfCode = shelfCode, WarehouseId = warehouse.Id };
                _db.Shelves.Add(shelf);
            }

            // Gerçek stok: yeni parti + IN hareketi (PO fiyatı maliyet olur).
            _db.StockBatches.Add(new StockBatch
            {
                Id = Guid.NewGuid(),
                ProductId = line.ProductId,
                ShelfId = shelf.Id,
                Quantity = input.ReceiveQuantity,
                ExpirationDate = input.ExpirationDate ?? now.AddYears(2),
                ReceivedDate = now,
                PurchasePrice = line.UnitPrice,
            });
            _db.Transactions.Add(new Transaction
            {
                Id = Guid.NewGuid(),
                ProductId = line.ProductId,
                StaffId = staffId,
                Quantity = input.ReceiveQuantity,
                TransactionType = TransactionType.IN,
                TransactionDate = now,
                Reason = TransactionReason.Initial,
                Note = "Mal kabul — Sipariş " + po.OrderNo,
                UnitPriceAtTransaction = line.UnitPrice,
            });

            line.ReceivedQuantity += input.ReceiveQuantity;
            receivedTotal += input.ReceiveQuantity;
        }

        if (receivedTotal <= 0)
            return PoResult.Fail("Teslim alınan miktar sıfır.");

        // Durum: tüm satırlar tamamlandıysa Received, aksi halde PartiallyReceived.
        var allDone = po.Lines.All(l => l.Remaining <= 0);
        po.Status = allDone ? PurchaseOrderStatus.Received : PurchaseOrderStatus.PartiallyReceived;

        await _db.SaveChangesAsync(ct);
        return PoResult.Ok(
            allDone ? "Tüm kalemler teslim alındı, sipariş kapandı." : "Kısmi mal kabul yapıldı, stok güncellendi.");
    }
}

// ─── İptal ───────────────────────────────────────────────────────────
public record CancelPurchaseOrderCommand(Guid Id) : IRequest<PoResult>;

public class CancelPurchaseOrderCommandHandler : IRequestHandler<CancelPurchaseOrderCommand, PoResult>
{
    private readonly IApplicationDbContext _db;
    public CancelPurchaseOrderCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<PoResult> Handle(CancelPurchaseOrderCommand req, CancellationToken ct)
    {
        var po = await _db.PurchaseOrders.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == req.Id, ct);
        if (po == null) return PoResult.Fail("Sipariş bulunamadı.");
        if (po.Status == PurchaseOrderStatus.Received)
            return PoResult.Fail("Tamamlanmış sipariş iptal edilemez.");
        if (po.Lines.Any(l => l.ReceivedQuantity > 0))
            return PoResult.Fail("Kısmen teslim alınmış sipariş iptal edilemez (stok girdi). Yeni belgeyle düzeltin.");

        po.Status = PurchaseOrderStatus.Cancelled;
        await _db.SaveChangesAsync(ct);
        return PoResult.Ok("Sipariş iptal edildi.");
    }
}
