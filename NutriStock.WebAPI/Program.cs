using System;
using System.Linq;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using NutriStock.Application;
using NutriStock.Application.Interfaces;
using NutriStock.Infrastructure;
using NutriStock.Infrastructure.Persistence;
using NutriStock.WebAPI.Middleware;
using NutriStock.WebAPI.Services;

var builder = WebApplication.CreateBuilder(args);

// ─── Faz 0: sırlar git dışında ─────────────────────────────────────────
// appsettings.json artık şablon; gerçek bağlantı cümlesi ve JWT anahtarı
// appsettings.Local.json'da yaşar (gitignore'da). En son eklendiği için
// aynı anahtarları ezer.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection bulunamadı. " +
        "NutriStock.WebAPI/appsettings.Local.json dosyasını oluşturun " +
        "(şablon: appsettings.Local.json.example).");

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException(
        "Jwt:Key eksik veya 32 karakterden kısa. " +
        "NutriStock.WebAPI/appsettings.Local.json dosyasını oluşturun " +
        "(şablon: appsettings.Local.json.example).");

// Kestrel Port Ayarı (HTTP 5175)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5175, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1AndHttp2;
    });
});

// Servis Kayıtları
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ─── Faz 0: istek sahibinin kimliği (audit damgalama için) ───
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

// Faz 4E — Webhook teslimatı (fire-and-forget, HMAC imzalı).
builder.Services.AddHttpClient();
builder.Services.AddSingleton<NutriStock.Application.Interfaces.IWebhookDispatcher,
    NutriStock.Infrastructure.Services.WebhookDispatcher>();

// ─── Faz 3C: zamanlanmış bildirim motoru (in-process) ───
builder.Services.AddHostedService<NutriStock.WebAPI.Services.NotificationSchedulerService>();

// ─── Faz 0: CORS beyaz listesi ──────────────────────────────────────────
// Mobil uygulama CORS'a takılmaz (tarayıcı değil); bu liste web paneli
// içindir. Config boşsa yalnız Development'ta serbest bırakılır.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                     ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Default", policy =>
    {
        if (allowedOrigins.Length > 0)
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        else if (builder.Environment.IsDevelopment())
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        // Prod + boş liste ⇒ hiçbir origin'e izin verilmez (bilinçli).
    });
});

// ─── Sprint 5D: JWT Bearer authentication ─────────────────────────────
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "NutriStock";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "NutriStockMobile";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Dev: telefonlar düz HTTP konuşur. Prod: HTTPS zorunlu.
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

// ─── Faz 0: varsayılan-KAPALI yetkilendirme ─────────────────────────────
// FallbackPolicy: üzerinde hiçbir [Authorize]/[AllowAnonymous] olmayan her
// endpoint otomatik olarak "giriş yapmış kullanıcı" ister. Yeni eklenen bir
// controller'ı korumayı unutmak artık mümkün değil.
//
// ─── Faz 1 (Sprint 1A): rol yetki matrisi ──────────────────────────────
// Dört rol, üç seviye:
//   (fallback)  → her giriş yapmış kullanıcı (Viewer dahil): tüm GET'ler
//   CanOperate  → Admin+Manager+Staff: stok girişi/çıkışı/düzeltme, belge
//                 oluşturma, cari kartı açma
//   CanManage   → Admin+Manager: silme işlemleri, ödeme kaydı, firma
//                 profili, toplu içe aktarma
//   Admin-only  → [Authorize(Roles="Admin")]: kullanıcı yönetimi, wipe,
//                 fiyat scraper'ı
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy("CanOperate", p => p.RequireRole("Admin", "Manager", "Staff"));
    options.AddPolicy("CanManage",  p => p.RequireRole("Admin", "Manager"));
});

// ─── Faz 0: auth endpoint'lerine IP başına hız sınırı ──────────────────
// Hesap kilidi (LoginCommand) kullanıcı-bazlı savunmadır; bu katman da
// tek IP'den gelen toplu deneme/refresh spam'ini keser.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // Faz 4E — Public API: dış sistem başına (X-Api-Key) 100 istek/dk.
    // Anahtar yoksa IP'ye göre bölümlenir. Kötüye kullanım/DoS'a karşı.
    options.AddPolicy("publicapi", httpContext =>
    {
        var apiKey = httpContext.Request.Headers["X-Api-Key"].ToString();
        var partition = !string.IsNullOrEmpty(apiKey)
            ? apiKey
            : (httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: partition,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

var app = builder.Build();

// Middleware Hattı
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("Default");
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Veritabanı Otomatik Örnek Veri (Seeding)
using (var scope = app.Services.CreateScope())
{
    // ─── Sprint 5D: apply any pending EF migrations automatically ───
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate();

    var context = scope.ServiceProvider.GetRequiredService<NutriStock.Application.Interfaces.IApplicationDbContext>();

    // 1. Warehouse
    var warehouse = context.Warehouses.FirstOrDefault(w => w.Name == "Ana Depo");
    if (warehouse == null)
    {
        warehouse = new NutriStock.Domain.Entities.Warehouse { Id = Guid.NewGuid(), Name = "Ana Depo", TempType = NutriStock.Domain.Enums.TempType.Cold };
        context.Warehouses.Add(warehouse);
    }

    // 2. Shelf
    var shelf = context.Shelves.FirstOrDefault(s => s.ShelfCode == "A-1" && s.WarehouseId == warehouse.Id);
    if (shelf == null)
    {
        shelf = new NutriStock.Domain.Entities.Shelf { Id = Guid.NewGuid(), ShelfCode = "A-1", WarehouseId = warehouse.Id };
        context.Shelves.Add(shelf);
    }

    // 3. Product
    var product = context.Products.FirstOrDefault(p => p.Barcode == "8690504001");
    if (product == null)
    {
        product = new NutriStock.Domain.Entities.Product
        {
            Id = Guid.NewGuid(),
            Name = "Süt 1L",
            Barcode = "8690504001",
            Unit = NutriStock.Domain.Enums.Unit.Litre,
            MinStockLevel = 10,
            CreatedAt = DateTime.UtcNow,
            Location = "Mutfak"
        };
        context.Products.Add(product);
    }

    // 4. StockBatch
    var stockBatch = context.StockBatches.FirstOrDefault(sb => sb.ProductId == product.Id && sb.ShelfId == shelf.Id);
    if (stockBatch == null)
    {
        stockBatch = new NutriStock.Domain.Entities.StockBatch
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            ShelfId = shelf.Id,
            Quantity = 65,
            ExpirationDate = DateTime.UtcNow.AddDays(15),
            ReceivedDate = DateTime.UtcNow
        };
        context.StockBatches.Add(stockBatch);
    }

    // ─── Sprint 5D: default admin user ──────────────────────────────
    // First-launch seed. If no Admin exists, create admin/admin123.
    // Faz 0: MustChangePassword=true — ilk girişte parola değiştirme
    // ekranı zorunlu, admin123 sahada yaşayamaz.
    var hasAdmin = context.Users.Any(u => u.Role == "Admin");
    if (!hasAdmin)
    {
        var adminUser = new NutriStock.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "admin",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
            FullName = "Yönetici",
            Role = "Admin",
            IsActive = true,
            MustChangePassword = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Users.Add(adminUser);
        Console.WriteLine("--> Seed: default admin user created (admin / admin123). İlk girişte parola değişimi zorunlu.");
    }

    context.SaveChangesAsync(default).GetAwaiter().GetResult();
}

app.Run();
