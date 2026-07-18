using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Inventory.Commands;

// ─────────────────────────────────────────────────────────────────
// Sprint 21 — Tüm envanteri sil
//
// Hatalı içe aktarma sonrası kullanıcı tek tek 1500 ürünü silemez —
// bu komut Products + StockBatches + Transactions tablolarını topluca
// temizler. Documents / Payments / Parties tablolarına dokunmaz çünkü
// onlar parasal kayıt; sadece "stok" tarafını siler.
//
// Confirmation: API katmanı bu komutu çağırmadan önce mutlaka kullanıcı
// onayı almalı (mobil tarafta "TÜMÜ SİLİNECEK, devam?" alert).
// ─────────────────────────────────────────────────────────────────

public class WipeInventoryCommand : IRequest<WipeInventoryResult>
{
    /// <summary>
    /// Ek güvenlik: kullanıcı "WIPE" yazmadan komut yürütülmez. Mobil
    /// tarafta TextInput ile alınır, backend re-validate eder.
    /// </summary>
    public string Confirmation { get; set; } = string.Empty;
}

public class WipeInventoryResult
{
    public bool   Success           { get; set; }
    public string Message           { get; set; } = string.Empty;
    public int    ProductsDeleted   { get; set; }
    public int    BatchesDeleted    { get; set; }
    public int    TransactionsDeleted { get; set; }
}

public class WipeInventoryCommandHandler
    : IRequestHandler<WipeInventoryCommand, WipeInventoryResult>
{
    private readonly IApplicationDbContext _db;
    public WipeInventoryCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<WipeInventoryResult> Handle(WipeInventoryCommand req, CancellationToken ct)
    {
        var result = new WipeInventoryResult();

        if (!string.Equals(req.Confirmation?.Trim(), "WIPE", StringComparison.OrdinalIgnoreCase))
        {
            result.Success = false;
            result.Message = "Onay kelimesi hatalı. 'WIPE' yazmalısın.";
            return result;
        }

        // Sırayla sil — FK kısıtları önce çocukları gerektirir.
        var txs      = await _db.Transactions.ToListAsync(ct);
        var batches  = await _db.StockBatches.ToListAsync(ct);
        var products = await _db.Products.ToListAsync(ct);

        result.TransactionsDeleted = txs.Count;
        result.BatchesDeleted      = batches.Count;
        result.ProductsDeleted     = products.Count;

        _db.Transactions.RemoveRange(txs);
        _db.StockBatches.RemoveRange(batches);
        _db.Products.RemoveRange(products);

        await _db.SaveChangesAsync(ct);

        result.Success = true;
        result.Message = $"{result.ProductsDeleted} ürün, {result.BatchesDeleted} parti, " +
                         $"{result.TransactionsDeleted} işlem silindi.";
        return result;
    }
}
