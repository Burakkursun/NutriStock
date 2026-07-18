using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Infrastructure.Services;

namespace NutriStock.WebAPI.Services
{
    /// <summary>
    /// Faz 3C — günlük özet taraması + push gönderimi.
    ///
    /// Hem zamanlanmış görev (NotificationSchedulerService) hem manuel test
    /// ucu (POST /api/System/run-digest) aynı bu metodu çağırır — tek gerçek.
    /// Kritik stok (MinStockLevel altı) ve 7 gün içinde SKT dolan partileri
    /// tarar, kayıtlı aktif cihazlara özet bildirim gönderir.
    /// </summary>
    public static class DailyDigest
    {
        public class Result
        {
            public int LowStockCount { get; set; }
            public int ExpiringCount { get; set; }
            public int DevicesNotified { get; set; }
            public string Message { get; set; } = string.Empty;
        }

        public static async Task<Result> RunAsync(
            IApplicationDbContext db, IExpoPushService push, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var horizon = now.AddDays(7);

            // Kritik stok — MinStockLevel altındaki ürünler.
            var lowStock = await db.Products
                .Where(p => p.MinStockLevel > 0
                         && p.StockBatches.Sum(b => b.Quantity) <= p.MinStockLevel)
                .Select(p => p.Name)
                .Take(20)
                .ToListAsync(ct);

            // 7 gün içinde SKT dolan, hâlâ stoklu partiler (ürün adı bazında).
            var expiring = await db.StockBatches
                .Where(b => b.Quantity > 0 && b.ExpirationDate >= now && b.ExpirationDate <= horizon)
                .Select(b => b.Product.Name)
                .Distinct()
                .Take(20)
                .ToListAsync(ct);

            var result = new Result
            {
                LowStockCount = lowStock.Count,
                ExpiringCount = expiring.Count,
            };

            if (lowStock.Count == 0 && expiring.Count == 0)
            {
                result.Message = "Günlük tarama: kritik stok/SKT uyarısı yok.";
                return result;
            }

            var tokens = await db.PushDeviceTokens
                .Where(t => t.IsActive)
                .Select(t => t.ExpoToken)
                .ToListAsync(ct);

            // Özet metni — iki başlığı tek bildirimde birleştir.
            var parts = new List<string>();
            if (lowStock.Count > 0)
                parts.Add(lowStock.Count + " ürün kritik stokta");
            if (expiring.Count > 0)
                parts.Add(expiring.Count + " ürünün SKT'si yaklaşıyor");
            var body = string.Join(" · ", parts) + ".";

            result.Message = "Günlük tarama: " + body;

            if (tokens.Count == 0)
                return result;   // kayıtlı cihaz yok, mesaj hazır ama gönderilmedi

            var msgs = tokens.Select(t => new ExpoPushMessage
            {
                To = t,
                Title = "📋 NutriStock Günlük Özet",
                Body = body,
                Data = new { type = "daily_digest", lowStock, expiring },
            });
            result.DevicesNotified = await push.SendAsync(msgs, ct);
            return result;
        }
    }
}
