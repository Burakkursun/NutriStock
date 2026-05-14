using NutriStock.Application;
using NutriStock.Infrastructure;
using NutriStock.WebAPI.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Linq;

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

var app = builder.Build();

// Middleware Hattı
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseAuthorization();
app.MapControllers();

// Veritabanı Otomatik Örnek Veri (Seeding)
using (var scope = app.Services.CreateScope())
{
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

    // 3. Product (Location hatası burada çözüldü)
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
            Location = "Mutfak" // Zorunlu alan eklendi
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

    context.SaveChangesAsync(default).GetAwaiter().GetResult();
}

app.Run();