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
    DbSet<ApiKey> ApiKeys { get; }
    DbSet<WebhookSubscription> WebhookSubscriptions { get; }

    // ─── Sprint 5D ───
    DbSet<User> Users { get; }

    // ─── Faz 0 — refresh token store ───
    DbSet<RefreshToken> RefreshTokens { get; }

    // ─── Faz 1 (Sprint 1D) — denetim izi ───
    DbSet<AuditLog> AuditLogs { get; }

    // ─── Faz 3A — satın alma siparişi ───
    DbSet<PurchaseOrder> PurchaseOrders { get; }
    DbSet<PurchaseOrderLine> PurchaseOrderLines { get; }

    // ─── Faz 3B — sayım oturumları ───
    DbSet<StocktakeSession> StocktakeSessions { get; }
    DbSet<StocktakeCount> StocktakeCounts { get; }

    // ─── Sprint 10 — document & party tables ───
    DbSet<Party>        Parties        { get; }
    DbSet<Document>     Documents      { get; }
    DbSet<DocumentLine> DocumentLines  { get; }

    // ─── Sprint 15 — single-row company profile ───
    DbSet<CompanyProfile> CompanyProfiles { get; }

    // ─── Sprint 19 — payments ledger ───
    DbSet<Payment> Payments { get; }

    // ─── Sprint 20 — push device tokens ───
    DbSet<PushDeviceToken> PushDeviceTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
