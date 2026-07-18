using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace NutriStock.Infrastructure.Services;

// ─────────────────────────────────────────────────────────────────
// Sprint 20 — Expo Push API client.
//
// Expo "https://exp.host/--/api/v2/push/send" endpoint'i bir veya birden
// çok mesaj alır, JSON. Bu service küçük ve sadece "send" yapar. Birden
// çok cihaza tek seferde göndermek için tek liste gönderilir.
// ─────────────────────────────────────────────────────────────────
public interface IExpoPushService
{
    Task<int> SendAsync(IEnumerable<ExpoPushMessage> messages, CancellationToken ct);
}

public class ExpoPushMessage
{
    [JsonPropertyName("to")]    public string  To    { get; set; } = string.Empty;
    [JsonPropertyName("title")] public string  Title { get; set; } = string.Empty;
    [JsonPropertyName("body")]  public string  Body  { get; set; } = string.Empty;
    [JsonPropertyName("sound")] public string? Sound { get; set; } = "default";
    [JsonPropertyName("data")]  public object? Data  { get; set; }
}

public class ExpoPushService : IExpoPushService
{
    private static readonly HttpClient _client = new HttpClient
    {
        BaseAddress = new Uri("https://exp.host/")
    };

    public async Task<int> SendAsync(IEnumerable<ExpoPushMessage> messages, CancellationToken ct)
    {
        var list = messages.ToList();
        if (list.Count == 0) return 0;

        // Expo accepts a single array (max 100 per batch).
        var sent = 0;
        for (int i = 0; i < list.Count; i += 100)
        {
            var batch = list.GetRange(i, Math.Min(100, list.Count - i));
            using var req = new HttpRequestMessage(HttpMethod.Post, "/--/api/v2/push/send")
            {
                Content = JsonContent.Create(batch)
            };
            req.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));

            var resp = await _client.SendAsync(req, ct);
            // We don't read receipts here — Expo's docs note that delivery
            // confirmation needs a second receipts call. For "warn the
            // warehouse manager" use cases, fire-and-forget is acceptable.
            if (resp.IsSuccessStatusCode) sent += batch.Count;
        }
        return sent;
    }
}
