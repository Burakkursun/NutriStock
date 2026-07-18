using System.Reflection;
using System.Text.Json;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.Behaviors;

/// <summary>
/// Faz 1 (Sprint 1D) — otomatik denetim izi (SRS #9).
///
/// Adı "Command" ile biten her MediatR isteği bir AuditLogs satırı üretir.
/// Handler'a EN YAKIN behavior olarak kayıtlıdır (Program: AddOpenBehavior
/// sırası), yani doğrulamadan geçemeyen istekler loglanmaz — log yalnız
/// gerçekten YÜRÜTÜLEN işlemleri anlatır. Handler exception fırlatırsa
/// satır Success=false ile yine yazılır (başarısız yıkıcı denemeler de iz).
///
/// Güvenlik: parametre özeti üretilirken adı parola/token/sır çağrıştıran
/// property'ler REDAKTE edilir (aşağıdaki liste). Bir sırrın loga sızması,
/// logun kendisinden büyük açık olur.
///
/// Bilinçli hariç tutma: RefreshTokenCommand — her cihazda saatte bir
/// çalışır; logu gürültüye boğar, güvenlik değeri düşüktür (login zaten
/// loglu). Yeni bir komutu hariç tutmak için SkippedCommands'a ekleyin.
/// </summary>
public class AuditBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly string[] SkippedCommands = { "RefreshTokenCommand" };

    private static readonly string[] RedactedNameParts =
        { "password", "token", "hash", "secret", "key" };

    private const int MaxDetailLength = 1000;

    // Yazım İZOLE scope'ta yapılır: handler'ın DbContext'ine dokunursak,
    // handler'ın bilerek KAYDETMEDEN bıraktığı yarım değişiklikleri audit
    // SaveChanges'i yanlışlıkla kalıcılaştırabilirdi.
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ICurrentUserService _currentUser;

    public AuditBehavior(IServiceScopeFactory scopeFactory, ICurrentUserService currentUser)
    {
        _scopeFactory = scopeFactory;
        _currentUser = currentUser;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var typeName = typeof(TRequest).Name;
        var isAuditable = typeName.EndsWith("Command") && !SkippedCommands.Contains(typeName);

        if (!isAuditable)
            return await next();

        var action = typeName.Substring(0, typeName.Length - "Command".Length);

        try
        {
            var response = await next();
            await WriteLogAsync(action, DetectSuccess(response), request, cancellationToken);
            return response;
        }
        catch
        {
            await WriteLogAsync(action, false, request, cancellationToken);
            throw;
        }
    }

    private async Task WriteLogAsync(string action, bool success, TRequest request, CancellationToken ct)
    {
        try
        {
            // Kullanıcı bilgisi DIŞ scope'tan okunur (HttpContext orada),
            // yazım ise temiz bir iç scope'un DbContext'iyle yapılır.
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

            db.AuditLogs.Add(new AuditLog
            {
                Action = action,
                Success = success,
                UserId = _currentUser.UserId,
                Username = _currentUser.Username,
                IpAddress = _currentUser.IpAddress,
                Detail = BuildDetail(request),
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            // Audit yazımı asıl işlemi ASLA düşürmez. (Sessiz geçiş burada
            // bilinçli: log DB'ye yazılamıyorsa operasyon durmamalı.)
        }
    }

    /// <summary>Yanıtta bool Success property'si varsa onu oku; yoksa true say.</summary>
    private static bool DetectSuccess(TResponse? response)
    {
        if (response == null) return false;
        var prop = response.GetType().GetProperty("Success", BindingFlags.Public | BindingFlags.Instance);
        if (prop != null && prop.PropertyType == typeof(bool))
            return (bool)(prop.GetValue(response) ?? false);
        return true;
    }

    /// <summary>Komutun public property'lerinden redaksiyonlu, kısaltılmış JSON özet.</summary>
    private static string? BuildDetail(TRequest request)
    {
        try
        {
            var dict = new Dictionary<string, object?>();
            foreach (var p in typeof(TRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead) continue;

                // Koleksiyon/karmaşık tipleri özetle — satır listesi yerine sayısı yeter.
                var value = p.GetValue(request);
                var lowerName = p.Name.ToLowerInvariant();

                if (RedactedNameParts.Any(r => lowerName.Contains(r)))
                {
                    dict[p.Name] = "***";
                }
                else if (value is byte[] bytes)
                {
                    dict[p.Name] = $"[{bytes.Length} bayt]";
                }
                else if (value is System.Collections.IEnumerable list && value is not string)
                {
                    var count = 0;
                    foreach (var _ in list) count++;
                    dict[p.Name] = $"[{count} kalem]";
                }
                else
                {
                    dict[p.Name] = value;
                }
            }

            var json = JsonSerializer.Serialize(dict);
            return json.Length > MaxDetailLength
                ? json.Substring(0, MaxDetailLength)
                : json;
        }
        catch
        {
            return null;
        }
    }
}
