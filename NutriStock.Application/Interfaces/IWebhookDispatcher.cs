namespace NutriStock.Application.Interfaces
{
    // Faz 4E — Webhook dağıtıcısı. Enqueue çağrısı isteği BLOKLAMAZ; teslimat
    // arka planda yapılır. Uygulama katmanı yalnız bu arayüzü bilir; HTTP/HMAC
    // ayrıntıları Infrastructure'daki WebhookDispatcher'da.
    public interface IWebhookDispatcher
    {
        // Örn: Enqueue("stock.added", new { barcode, name, quantity }).
        void Enqueue(string eventName, object payload);
    }
}
