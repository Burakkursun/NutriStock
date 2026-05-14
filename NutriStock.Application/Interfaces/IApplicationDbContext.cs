using Microsoft.EntityFrameworkCore;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Product> Products { get; }
    DbSet<Warehouse> Warehouses { get; }
    DbSet<Shelf> Shelves { get; }
    DbSet<StockBatch> StockBatches { get; }
    DbSet<Staff> Staff { get; }
    DbSet<Transaction> Transactions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
