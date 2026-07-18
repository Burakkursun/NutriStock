using System;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NutriStock.Application.Interfaces;

namespace NutriStock.Infrastructure.Services
{
    // Faz 4E — Webhook teslimatı. Fire-and-forget: Enqueue arka planda kendi DI
    // kapsamını açar, eşleşen abonelere HMAC-SHA256 imzalı JSON POST'lar.
    // İmza:  X-NutriStock-Signature: sha256=<hex(HMAC(secret, body))>
    public class WebhookDispatcher : IWebhookDispatcher
    {
        // Tek paylaşımlı HttpClient (soket tükenmesini önler). Fire-and-forget
        // arka plan teslimatı için yeterli; IHttpClientFactory bağımlılığı yok.
        private static readonly HttpClient _client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8)
        };

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<WebhookDispatcher> _log;

        public WebhookDispatcher(
            IServiceScopeFactory scopeFactory,
            ILogger<WebhookDispatcher> log)
        {
            _scopeFactory = scopeFactory;
            _log = log;
        }

        public void Enqueue(string eventName, object payload)
        {
            // İsteği bloklamadan arka planda teslim et.
            _ = Task.Run(() => DispatchAsync(eventName, payload));
        }

        private async Task DispatchAsync(string eventName, object payload)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

                var subs = await db.WebhookSubscriptions.Where(w => w.IsActive).ToListAsync();
                var matching = subs.Where(w =>
                        w.Events == "*" ||
                        w.Events.Split(',').Select(x => x.Trim()).Contains(eventName))
                    .ToList();
                if (matching.Count == 0) return;

                var body = JsonSerializer.Serialize(new
                {
                    @event = eventName,
                    timestamp = DateTime.UtcNow,
                    data = payload
                });

                foreach (var w in matching)
                {
                    try
                    {
                        var sig = HmacHex(body, w.Secret);
                        var req = new HttpRequestMessage(HttpMethod.Post, w.Url)
                        {
                            Content = new StringContent(body, Encoding.UTF8, "application/json")
                        };
                        req.Headers.TryAddWithoutValidation("X-NutriStock-Event", eventName);
                        req.Headers.TryAddWithoutValidation("X-NutriStock-Signature", "sha256=" + sig);

                        var resp = await _client.SendAsync(req);
                        w.LastDeliveryAtUtc = DateTime.UtcNow;
                        w.LastStatusCode = (int)resp.StatusCode;
                        w.FailureCount = resp.IsSuccessStatusCode ? 0 : w.FailureCount + 1;
                    }
                    catch (Exception ex)
                    {
                        w.LastDeliveryAtUtc = DateTime.UtcNow;
                        w.LastStatusCode = 0;
                        w.FailureCount += 1;
                        _log.LogWarning(ex, "Webhook teslim hatası: {Url}", w.Url);
                    }
                }

                await db.SaveChangesAsync(default);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Webhook dağıtımı başarısız ({Event})", eventName);
            }
        }

        private static string HmacHex(string body, string secret)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret ?? string.Empty));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
            var sb = new StringBuilder(hash.Length * 2);
            foreach (var b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
