using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using System.Reflection;

namespace NutriStock.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    private readonly ICurrentUserService? _currentUser;

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        ICurrentUserService? currentUser = null) : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Shelf> Shelves => Set<Shelf>();
    public DbSet<StockBatch> StockBatches => Set<StockBatch>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();

    // ─── Sprint 5D ───
    public DbSet<User> Users => Set<User>();

    // ─── Faz 0 — refresh token store ───
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    // ─── Faz 1 (Sprint 1D) — denetim izi ───
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // ─── Faz 3A — satın alma siparişi ───
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();

    // ─── Faz 3B — sayım oturumları ───
    public DbSet<StocktakeSession> StocktakeSessions => Set<StocktakeSession>();
    public DbSet<StocktakeCount> StocktakeCounts => Set<StocktakeCount>();

    // ─── Sprint 10 — document & party tables ───
    public DbSet<Party>        Parties       => Set<Party>();
    public DbSet<Document>     Documents     => Set<Document>();
    public DbSet<DocumentLine> DocumentLines => Set<DocumentLine>();

    // ─── Sprint 15 — single-row company profile ───
    public DbSet<CompanyProfile> CompanyProfiles => Set<CompanyProfile>();

    // ─── Sprint 19 — payments ledger ───
    public DbSet<Payment> Payments => Set<Payment>();

    // ─── Sprint 20 — push device tokens ───
    public DbSet<PushDeviceToken> PushDeviceTokens => Set<PushDeviceToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Ensure Barcode is unique
        builder.Entity<Product>()
            .HasIndex(p => p.Barcode)
            .IsUnique();

        // ─── Sprint 5D — Users.Username must be unique. ───
        builder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        // ─── Faz 0 — refresh tokens ───
        // Lookup happens by hash on every /refresh call, so it's the unique
        // index. Cascade: deleting a user takes their sessions with them.
        builder.Entity<RefreshToken>(e =>
        {
            e.Property(r => r.TokenHash).HasMaxLength(64);
            e.HasIndex(r => r.TokenHash).IsUnique();
            e.HasIndex(r => r.UserId);
            e.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── Faz 1 (Sprint 1D) — denetim izi ───
        // Liste her zaman tarihe göre iner; kullanıcı ve işlem filtreleri
        // için ikincil indexler. Username/IP snapshot — FK bilinçli yok.
        builder.Entity<AuditLog>(e =>
        {
            e.Property(a => a.Action).HasMaxLength(64);
            e.Property(a => a.Username).HasMaxLength(64);
            e.Property(a => a.IpAddress).HasMaxLength(64);
            e.Property(a => a.Detail).HasMaxLength(1000);
            e.HasIndex(a => a.CreatedAtUtc);
            e.HasIndex(a => a.UserId);
            e.HasIndex(a => a.Action);
        });

        // ─── Faz 0 — Transaction → User audit link ───
        // SetNull: deleting an account must never delete or orphan-fail the
        // movement history it produced.
        builder.Entity<Transaction>()
            .HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // ─── Sprint 10 — Document / Party constraints + cascades ───
        // Indexes speed up the two most common queries:
        //   (a) "search irsaliye by DocumentNo"
        //   (b) "list documents in a date range"
        builder.Entity<Document>()
            .HasIndex(d => d.DocumentNo);
        builder.Entity<Document>()
            .HasIndex(d => d.DocumentDate);

        // Party lookup by name (autocomplete on the new-document form).
        builder.Entity<Party>()
            .HasIndex(p => p.Name);

        // When a document is deleted (admin tooling), its lines go too —
        // they have no meaning without the header. The Product reference
        // stays as Restrict so we can never orphan a product just by
        // tidying old paperwork.
        builder.Entity<DocumentLine>()
            .HasOne(l => l.Document)
            .WithMany(d => d.Lines)
            .HasForeignKey(l => l.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<DocumentLine>()
            .HasOne(l => l.Product)
            .WithMany()
            .HasForeignKey(l => l.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // PartyId is optional on Documents (kitchen-floor consumption with no
        // counterparty), so the FK must be a SetNull on delete to avoid
        // orphaning legitimate paperwork when a party is decommissioned.
        builder.Entity<Document>()
            .HasOne(d => d.Party)
            .WithMany()
            .HasForeignKey(d => d.PartyId)
            .OnDelete(DeleteBehavior.SetNull);

        // ─── Sprint 19 — Payment is firmly tied to a Party. Deleting a
        // party is not allowed if Payments exist (Restrict) — otherwise
        // we'd silently break the ledger history.
        builder.Entity<Payment>()
            .HasOne(p => p.Party)
            .WithMany()
            .HasForeignKey(p => p.PartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Payment>()
            .HasIndex(p => p.PartyId);
        builder.Entity<Payment>()
            .HasIndex(p => p.PaymentDate);

        // Sprint 20 — Expo Push token unique
        builder.Entity<PushDeviceToken>()
            .HasIndex(t => t.ExpoToken)
            .IsUnique();

        // ─── Faz 3A — satın alma siparişi ───
        builder.Entity<PurchaseOrder>(e =>
        {
            e.Property(p => p.OrderNo).HasMaxLength(64);
            e.Property(p => p.Notes).HasMaxLength(1000);
            e.HasIndex(p => p.OrderNo);
            e.HasIndex(p => p.Status);
            e.HasIndex(p => p.OrderDate);
            // Cari silinse bile sipariş geçmişi kalsın.
            e.HasOne(p => p.Party).WithMany().HasForeignKey(p => p.PartyId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<PurchaseOrderLine>(e =>
        {
            e.Property(l => l.ShelfCode).HasMaxLength(64);
            e.Property(l => l.Note).HasMaxLength(500);
            e.Ignore(l => l.Remaining);   // hesaplanan alan — kolon değil
            e.HasIndex(l => l.PurchaseOrderId);
            // Sipariş silinince satırları da git; ürün referansı korunur.
            e.HasOne(l => l.PurchaseOrder).WithMany(p => p.Lines)
                .HasForeignKey(l => l.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Product).WithMany()
                .HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        // ─── Faz 3B — sayım oturumları ───
        builder.Entity<StocktakeSession>(e =>
        {
            e.Property(s => s.SessionNo).HasMaxLength(64);
            e.Property(s => s.Notes).HasMaxLength(1000);
            e.HasIndex(s => s.SessionNo);
            e.HasIndex(s => s.Status);
            e.HasOne(s => s.Warehouse).WithMany().HasForeignKey(s => s.WarehouseId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<StocktakeCount>(e =>
        {
            e.Ignore(c => c.Variance);
            e.HasIndex(c => c.StocktakeSessionId);
            // Aynı üründen oturumda tek satır olsun (upsert mantığı).
            e.HasIndex(c => new { c.StocktakeSessionId, c.ProductId }).IsUnique();
            e.HasOne(c => c.Session).WithMany(s => s.Counts)
                .HasForeignKey(c => c.StocktakeSessionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Product).WithMany()
                .HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        ConfigureColumnFacets(builder);

        base.OnModelCreating(builder);
    }

    // ─── Faz 0 — model ile veritabanını eşitleme ───────────────────────
    // Önceki sprint'lerin ELLE yazılmış migration'ları kolon uzunluklarını,
    // default'ları ve index'leri doğrudan SQL tarafında tanımlamıştı; C#
    // modeli bunları hiç bilmiyordu. dotnet-ef bu farkı "drift" olarak
    // görüp geri almaya çalışıyordu. Bu metod DB'deki gerçek şemayı modelin
    // resmi tanımı yapar — bundan sonra tek doğruluk kaynağı model, tüm
    // migration'lar dotnet-ef ile üretilir.
    private static void ConfigureColumnFacets(ModelBuilder builder)
    {
        builder.Entity<Product>(e =>
        {
            // Faz 1 (Sprint 1C): görsel dosya adı (App_Data/product-images/).
            e.Property(p => p.ImageFileName).HasMaxLength(260);
            e.Property(p => p.Brand).HasMaxLength(128);
            e.Property(p => p.Category).HasMaxLength(128);
            e.Property(p => p.Description).HasMaxLength(1000);
            e.Property(p => p.MaterialType).HasMaxLength(128);
            e.Property(p => p.Sku).HasMaxLength(64);
            e.Property(p => p.Specification).HasMaxLength(128);
            e.Property(p => p.Subcategory).HasMaxLength(128);
            e.HasIndex(p => p.Category);
            e.HasIndex(p => p.Sku);
        });

        builder.Entity<Transaction>(e =>
        {
            e.Property(t => t.DestinationZone).HasMaxLength(128);
            e.Property(t => t.Note).HasMaxLength(500);
            e.Property(t => t.Recipient).HasMaxLength(128);
            e.Property(t => t.Requester).HasMaxLength(128);
            e.HasIndex(t => t.DestinationZone);
        });

        builder.Entity<StockBatch>(e =>
        {
            // Faz 4C (GS1-128): parti/lot numarası — GS1 AI (10), maks 20 hane.
            // Index geri-çağırma sorgusu için ("bu lot'tan hangi partiler var").
            e.Property(b => b.LotNumber).HasMaxLength(40);
            e.HasIndex(b => b.LotNumber);
        });

        // ─── Faz 4E: Open API + Webhook ───
        builder.Entity<ApiKey>(e =>
        {
            e.Property(k => k.Name).HasMaxLength(128);
            e.Property(k => k.Prefix).HasMaxLength(32);
            e.Property(k => k.SecretHash).HasMaxLength(128);
            e.Property(k => k.Scope).HasMaxLength(16);
            e.Property(k => k.CreatedBy).HasMaxLength(64);
            e.HasIndex(k => k.Prefix).IsUnique(); // gelen istekte hızlı eşleme
        });

        builder.Entity<WebhookSubscription>(e =>
        {
            e.Property(w => w.Name).HasMaxLength(128);
            e.Property(w => w.Url).HasMaxLength(512);
            e.Property(w => w.Events).HasMaxLength(256);
            e.Property(w => w.Secret).HasMaxLength(128);
            e.Property(w => w.CreatedBy).HasMaxLength(64);
            e.HasIndex(w => w.IsActive);
        });

        builder.Entity<Party>(e =>
        {
            e.Property(p => p.Address).HasMaxLength(512);
            e.Property(p => p.City).HasMaxLength(128);
            e.Property(p => p.Email).HasMaxLength(256);
            e.Property(p => p.IsActive).HasDefaultValue(true);
            e.Property(p => p.Name).HasMaxLength(256);
            e.Property(p => p.Notes).HasMaxLength(1000);
            e.Property(p => p.Phone).HasMaxLength(64);
            e.Property(p => p.TaxNo).HasMaxLength(32);
        });

        builder.Entity<Document>(e =>
        {
            e.Property(d => d.DocumentNo).HasMaxLength(64).HasDefaultValue("");
            e.Property(d => d.Notes).HasMaxLength(1000);
            e.Property(d => d.TotalAmount).HasDefaultValue(0m);
            e.Property(d => d.TotalQuantity).HasDefaultValue(0m);
        });

        builder.Entity<DocumentLine>(e =>
        {
            e.Property(l => l.LineTotal).HasDefaultValue(0m);
            e.Property(l => l.Note).HasMaxLength(500);
            e.Property(l => l.UnitPrice).HasDefaultValue(0m);
        });

        builder.Entity<CompanyProfile>(e =>
        {
            e.Property(c => c.Address).HasMaxLength(512);
            e.Property(c => c.Currency).HasMaxLength(8).HasDefaultValue("TRY");
            e.Property(c => c.Email).HasMaxLength(256);
            e.Property(c => c.Industry).HasMaxLength(64).HasDefaultValue("General");
            e.Property(c => c.Name).HasMaxLength(256);
            e.Property(c => c.Phone).HasMaxLength(64);
            e.Property(c => c.TaxNo).HasMaxLength(32);
        });

        builder.Entity<Payment>(e =>
        {
            e.Property(p => p.Notes).HasMaxLength(500);
            e.Property(p => p.Reference).HasMaxLength(64);
        });

        builder.Entity<PushDeviceToken>(e =>
        {
            e.Property(t => t.DeviceName).HasMaxLength(128);
            e.Property(t => t.ExpoToken).HasMaxLength(256);
            e.Property(t => t.IsActive).HasDefaultValue(true);
            e.Property(t => t.Platform).HasMaxLength(16);
        });
    }

    // ─── Faz 0 — automatic audit stamping ───
    // Every INSERTed Transaction/Document gets the current login's UserId.
    // Done here (not per-handler) so a future handler can't forget it.
    // Outside an HTTP request (seeding, jobs) _currentUser yields null and
    // the rows stay unstamped, which is the honest answer.
    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        StampAuditFields();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void StampAuditFields()
    {
        var userId = _currentUser?.UserId;
        if (userId == null) return;

        foreach (var entry in ChangeTracker.Entries<Transaction>())
        {
            if (entry.State == EntityState.Added && entry.Entity.UserId == null)
                entry.Entity.UserId = userId;
        }

        foreach (var entry in ChangeTracker.Entries<Document>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CreatedByUserId == null)
                entry.Entity.CreatedByUserId = userId;
        }
    }
}
