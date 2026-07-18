using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.ApiKeys;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.WebAPI.Controllers
{
    // Faz 4E — Open API anahtar yönetimi. Yalnız Admin.
    // Ham anahtar SADECE oluşturma yanıtında bir kez döner; sonra geri alınamaz.
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class ApiKeysController : ControllerBase
    {
        private readonly IApplicationDbContext _db;
        public ApiKeysController(IApplicationDbContext db) => _db = db;

        public class CreateApiKeyDto
        {
            public string? Name { get; set; }
            public string? Scope { get; set; } // "read" | "write"
        }

        // POST /api/ApiKeys → { success, rawKey (bir kez!), key {...} }
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateApiKeyDto body)
        {
            if (body == null || string.IsNullOrWhiteSpace(body.Name))
                return BadRequest(new { success = false, message = "Ad gerekli." });

            var scope = (body.Scope == "write") ? "write" : "read";
            var (rawKey, prefix, secretHash) = ApiKeyHasher.Generate();

            var entity = new ApiKey
            {
                Id = Guid.NewGuid(),
                Name = body.Name.Trim(),
                Prefix = prefix,
                SecretHash = secretHash,
                Scope = scope,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedBy = User?.Identity?.Name
            };
            _db.ApiKeys.Add(entity);
            await _db.SaveChangesAsync(default);

            return Ok(new
            {
                success = true,
                rawKey, // ⚠️ yalnız burada; bir daha gösterilmez
                key = new { entity.Id, entity.Name, entity.Prefix, entity.Scope, entity.CreatedAtUtc }
            });
        }

        // GET /api/ApiKeys → gizli YOK, yalnız meta.
        [HttpGet]
        public async Task<IActionResult> List()
        {
            var keys = await _db.ApiKeys
                .OrderByDescending(k => k.CreatedAtUtc)
                .Select(k => new
                {
                    k.Id, k.Name, k.Prefix, k.Scope, k.IsActive,
                    k.CreatedAtUtc, k.LastUsedAtUtc, k.CreatedBy
                })
                .ToListAsync();
            return Ok(new { success = true, keys });
        }

        // DELETE /api/ApiKeys/{id} → iptal (soft: IsActive=false + sil).
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Revoke(Guid id)
        {
            var key = await _db.ApiKeys.FirstOrDefaultAsync(k => k.Id == id);
            if (key == null) return NotFound(new { success = false, message = "Anahtar bulunamadı." });
            _db.ApiKeys.Remove(key);
            await _db.SaveChangesAsync(default);
            return Ok(new { success = true, id });
        }
    }
}
