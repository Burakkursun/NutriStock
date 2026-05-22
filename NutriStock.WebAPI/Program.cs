using System;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using NutriStock.Application;
using NutriStock.Infrastructure;
using NutriStock.Infrastructure.Persistence;
using NutriStock.WebAPI.Middleware;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy =>
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        });
});

// ─── Sprint 5D: JWT Bearer authentication ─────────────────────────────
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "NutriStock";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "NutriStockMobile";
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key missing from appsettings.json.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false;  // dev: phones talk plain HTTP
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

builder.Services.AddAuthorization();

var app = builder.Build();

// Middleware Hattı
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Veritabanı Otomatik Örnek Veri (Seeding)
using (var scope = app.Services.CreateScope())
{
    // ─── Sprint 5D: apply any pending EF migrations automatically ───
    // This means the developer never has to run `dotnet ef database update`
    // manually — first launch creates all tables, subsequent launches just
    // verify everything is up-to-date. Safe for dev/demo environments.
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
    // The migration creates the empty Users table; this populates it.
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
            CreatedAt = DateTime.UtcNow
        };
        context.Users.Add(adminUser);
        Console.WriteLine("--> Seed: default admin user created (admin / admin123). Lütfen ilk girişten sonra parolayı değiştirin.");
    }

    context.SaveChangesAsync(default).GetAwaiter().GetResult();
}

app.Run();
