using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Interfaces;
using NutriStock.Infrastructure.Services;
using NutriStock.WebAPI.Services;
using Microsoft.EntityFrameworkCore;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Faz 2 (Sprint 2C) — Sistem Yönetim Paneli verileri (yalnız Admin).
    ///
    ///   GET /api/System/overview — yedek durumu + veritabanı sayaçları.
    ///
    /// Yedek dosyaları tools/backups/ altında (backup-nutristock.ps1 yazar).
    /// Bu uç yalnız OKUR — yedek almayı/geri yüklemeyi tetiklemez (o işlem
    /// zamanlanmış görev + belgelenmiş restore prosedürüyle yapılır).
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class SystemController : ControllerBase
    {
        private readonly IApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;

        public SystemController(IApplicationDbContext db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        // Faz 3C — günlük özeti şimdi elle çalıştır (zamanı beklemeden test).
        [HttpPost("run-digest")]
        public async Task<IActionResult> RunDigest([FromServices] IExpoPushService push, CancellationToken ct)
        {
            var r = await DailyDigest.RunAsync(_db, push, ct);
            return Ok(new
            {
                success = true,
                message = r.Message,
                lowStockCount = r.LowStockCount,
                expiringCount = r.ExpiringCount,
                devicesNotified = r.DevicesNotified,
            });
        }

        [HttpGet("overview")]
        public async Task<IActionResult> Overview(CancellationToken ct)
        {
            // ── Yedek klasörü: WebAPI content root'un bir üstündeki tools/backups ──
            var backupDir = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "..", "tools", "backups"));

            object backups;
            if (Directory.Exists(backupDir))
            {
                var files = Directory.GetFiles(backupDir, "nutristock-*.dump")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();

                var latest = files.FirstOrDefault();
                backups = new
                {
                    configured = true,
                    count = files.Count,
                    totalSizeBytes = files.Sum(f => f.Length),
                    latestAtUtc = latest?.LastWriteTimeUtc,
                    latestName = latest?.Name,
                    // Son yedek 48 saatten eskiyse UI uyarı göstersin.
                    stale = latest == null || latest.LastWriteTimeUtc < DateTime.UtcNow.AddHours(-48),
                };
            }
            else
            {
                backups = new { configured = false, count = 0, totalSizeBytes = 0L, latestAtUtc = (DateTime?)null, latestName = (string?)null, stale = true };
            }

            // ── Veritabanı sayaçları ──
            var db = new
            {
                products = await _db.Products.CountAsync(ct),
                users = await _db.Users.CountAsync(ct),
                warehouses = await _db.Warehouses.CountAsync(ct),
                documents = await _db.Documents.CountAsync(ct),
                parties = await _db.Parties.CountAsync(ct),
                auditLogs = await _db.AuditLogs.CountAsync(ct),
                activeUsers = await _db.Users.CountAsync(u => u.IsActive, ct),
            };

            return Ok(new { success = true, backups, database = db, serverTimeUtc = DateTime.UtcNow });
        }
    }
}
