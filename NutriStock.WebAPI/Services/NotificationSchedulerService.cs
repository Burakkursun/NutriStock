using NutriStock.Application.Interfaces;
using NutriStock.Infrastructure.Services;

namespace NutriStock.WebAPI.Services
{
    /// <summary>
    /// Faz 3C — zamanlanmış bildirim motoru (in-process BackgroundService).
    ///
    /// Hangfire yerine hafif yaklaşım: tek sunucuda üretim için yeterli, sıfır
    /// ekstra bağımlılık/DB tablosu. Her saat başı kontrol eder; yerel saat
    /// yapılandırılan saate (Notifications:DailyDigestHour, varsayılan 9)
    /// ulaştığında ve o gün henüz çalışmadıysa günlük özeti tetikler.
    ///
    /// Çok-instance dağıtım veya kalıcı iş kuyruğu/dashboard gerektiğinde
    /// Hangfire'a yükseltilir (aynı DailyDigest.RunAsync çağrılır).
    /// </summary>
    public class NotificationSchedulerService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _config;
        private readonly ILogger<NotificationSchedulerService> _logger;
        private DateTime? _lastRunDateLocal;

        public NotificationSchedulerService(
            IServiceScopeFactory scopeFactory,
            IConfiguration config,
            ILogger<NotificationSchedulerService> logger)
        {
            _scopeFactory = scopeFactory;
            _config = config;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var digestHour = int.TryParse(_config["Notifications:DailyDigestHour"], out var h) ? h : 9;

            // Açılışta kısa bekle (uygulama tam ayağa kalksın).
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var nowLocal = DateTime.Now;
                    var alreadyToday = _lastRunDateLocal.HasValue
                                       && _lastRunDateLocal.Value.Date == nowLocal.Date;

                    if (!alreadyToday && nowLocal.Hour >= digestHour)
                    {
                        _lastRunDateLocal = nowLocal;
                        await RunDigestAsync(stoppingToken);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Günlük özet zamanlayıcısında hata (yok sayıldı).");
                }

                // Saat başı kontrol — cache TTL/CPU açısından makul.
                try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken); } catch { break; }
            }
        }

        private async Task RunDigestAsync(CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var push = scope.ServiceProvider.GetRequiredService<IExpoPushService>();
            var result = await DailyDigest.RunAsync(db, push, ct);
            _logger.LogInformation("Günlük özet çalıştı: {Message} ({Devices} cihaz)",
                result.Message, result.DevicesNotified);
        }
    }
}
