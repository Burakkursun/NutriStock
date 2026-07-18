using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Infrastructure.Services;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Sprint 20 — Push notification REST surface.
    ///   POST /api/Push/register   — mobil cihazın Expo token'ını kaydet/güncelle
    ///   POST /api/Push/test       — mevcut kullanıcıya test bildirimi gönder
    ///   POST /api/Push/notify     — admin: bütün aktif cihazlara mesaj
    ///   POST /api/Push/notifyCriticalStock — backend bizim için low-stock taraması yapar ve gönderir
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PushController : ControllerBase
    {
        private readonly IApplicationDbContext _db;
        private readonly IExpoPushService _push;

        public PushController(IApplicationDbContext db, IExpoPushService push)
        {
            _db = db;
            _push = push;
        }

        public class RegisterDto
        {
            public string ExpoToken { get; set; } = string.Empty;
            public string? Platform { get; set; }
            public string? DeviceName { get; set; }
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto body, CancellationToken ct)
        {
            if (body == null || string.IsNullOrWhiteSpace(body.ExpoToken))
                return BadRequest(new { success = false, message = "ExpoToken gerekli." });

            var userId = TryParseSub();
            var token = body.ExpoToken.Trim();

            var existing = await _db.PushDeviceTokens
                .FirstOrDefaultAsync(t => t.ExpoToken == token, ct);

            if (existing == null)
            {
                _db.PushDeviceTokens.Add(new PushDeviceToken
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    ExpoToken = token,
                    Platform = body.Platform,
                    DeviceName = body.DeviceName,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    LastSeen = DateTime.UtcNow
                });
            }
            else
            {
                existing.UserId = userId ?? existing.UserId;
                if (body.Platform   != null) existing.Platform   = body.Platform;
                if (body.DeviceName != null) existing.DeviceName = body.DeviceName;
                existing.IsActive = true;
                existing.LastSeen = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true });
        }

        [HttpPost("test")]
        public async Task<IActionResult> Test(CancellationToken ct)
        {
            var userId = TryParseSub();
            var tokens = await _db.PushDeviceTokens
                .Where(t => t.IsActive && (userId == null || t.UserId == userId))
                .Select(t => t.ExpoToken)
                .ToListAsync(ct);

            if (tokens.Count == 0)
                return Ok(new { success = false, message = "Bu kullanıcı için kayıtlı cihaz yok." });

            var msgs = tokens.Select(t => new ExpoPushMessage
            {
                To    = t,
                Title = "NutriStock — Test",
                Body  = "Bildirim ayarın doğru çalışıyor. 🎉",
                Data  = new { type = "test" }
            });
            var sent = await _push.SendAsync(msgs, ct);
            return Ok(new { success = true, sent });
        }

        // Faz 1: tüm cihazlara toplu bildirim tetikler — Yönetici+.
        [HttpPost("notifyCriticalStock")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> NotifyCriticalStock(CancellationToken ct)
        {
            // Stok = MinStockLevel altında olan ürünleri özetle ve aktif tüm
            // cihazlara bir bildirim gönder.
            var lowStock = await _db.Products
                .Where(p => p.MinStockLevel > 0
                         && p.StockBatches.Sum(b => b.Quantity) <= p.MinStockLevel)
                .Select(p => p.Name)
                .Take(5)
                .ToListAsync(ct);

            if (lowStock.Count == 0)
                return Ok(new { success = true, message = "Düşük stok yok — bildirim gönderilmedi.", sent = 0 });

            var tokens = await _db.PushDeviceTokens
                .Where(t => t.IsActive)
                .Select(t => t.ExpoToken)
                .ToListAsync(ct);
            if (tokens.Count == 0)
                return Ok(new { success = true, message = "Kayıtlı cihaz yok.", sent = 0 });

            var summary = string.Join(", ", lowStock);
            var msgs = tokens.Select(t => new ExpoPushMessage
            {
                To    = t,
                Title = "⚠ Düşük Stok",
                Body  = lowStock.Count == 1
                    ? "Stoğu azalan ürün: " + summary
                    : lowStock.Count + " ürün stok seviyesinin altında: " + summary,
                Data  = new { type = "low_stock", products = lowStock }
            });
            var sent = await _push.SendAsync(msgs, ct);
            return Ok(new { success = true, sent });
        }

        private Guid? TryParseSub()
        {
            var sub = User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(sub, out var id) ? id : null;
        }
    }
}
