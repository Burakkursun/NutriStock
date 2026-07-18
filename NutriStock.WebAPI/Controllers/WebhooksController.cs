using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.WebAPI.Controllers
{
    // Faz 4E — Webhook abonelik yönetimi. Yalnız Admin.
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class WebhooksController : ControllerBase
    {
        private readonly IApplicationDbContext _db;
        private readonly IWebhookDispatcher _dispatcher;
        public WebhooksController(IApplicationDbContext db, IWebhookDispatcher dispatcher)
        {
            _db = db;
            _dispatcher = dispatcher;
        }

        public class CreateWebhookDto
        {
            public string? Name { get; set; }
            public string? Url { get; set; }
            public string? Events { get; set; } // "stock.added,stock.low" ya da "*"
        }

        // POST /api/Webhooks
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateWebhookDto body)
        {
            if (body == null || string.IsNullOrWhiteSpace(body.Name) || string.IsNullOrWhiteSpace(body.Url))
                return BadRequest(new { success = false, message = "Ad ve URL gerekli." });
            if (!body.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { success = false, message = "URL http(s) ile başlamalı." });

            var secret = "whsec_" + RandomHex(20);
            var entity = new WebhookSubscription
            {
                Id = Guid.NewGuid(),
                Name = body.Name.Trim(),
                Url = body.Url.Trim(),
                Events = string.IsNullOrWhiteSpace(body.Events) ? "*" : body.Events.Trim(),
                Secret = secret,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedBy = User?.Identity?.Name
            };
            _db.WebhookSubscriptions.Add(entity);
            await _db.SaveChangesAsync(default);

            return Ok(new { success = true, webhook = Project(entity) });
        }

        // GET /api/Webhooks
        [HttpGet]
        public async Task<IActionResult> List()
        {
            var hooks = await _db.WebhookSubscriptions
                .OrderByDescending(w => w.CreatedAtUtc)
                .ToListAsync();
            return Ok(new { success = true, webhooks = hooks.Select(Project) });
        }

        // DELETE /api/Webhooks/{id}
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var w = await _db.WebhookSubscriptions.FirstOrDefaultAsync(x => x.Id == id);
            if (w == null) return NotFound(new { success = false, message = "Abonelik bulunamadı." });
            _db.WebhookSubscriptions.Remove(w);
            await _db.SaveChangesAsync(default);
            return Ok(new { success = true, id });
        }

        // POST /api/Webhooks/{id}/test → deneme olayı gönderir.
        [HttpPost("{id:guid}/test")]
        public async Task<IActionResult> Test(Guid id)
        {
            var w = await _db.WebhookSubscriptions.FirstOrDefaultAsync(x => x.Id == id);
            if (w == null) return NotFound(new { success = false, message = "Abonelik bulunamadı." });
            _dispatcher.Enqueue("webhook.test", new { message = "NutriStock deneme olayı", webhookId = id });
            return Ok(new { success = true, message = "Deneme gönderildi; durum birkaç saniye içinde güncellenecek." });
        }

        private static object Project(WebhookSubscription w) => new
        {
            w.Id, w.Name, w.Url, w.Events, w.Secret, w.IsActive,
            w.CreatedAtUtc, w.LastDeliveryAtUtc, w.LastStatusCode, w.FailureCount, w.CreatedBy
        };

        private static string RandomHex(int bytes)
        {
            var buf = RandomNumberGenerator.GetBytes(bytes);
            var sb = new StringBuilder(bytes * 2);
            foreach (var b in buf) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
