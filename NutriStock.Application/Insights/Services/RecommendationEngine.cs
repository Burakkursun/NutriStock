using NutriStock.Application.DTOs;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Insights.Services;

/// <summary>
/// Rule-based recommendation engine. Stateless, pure functions only — accepts
/// pre-loaded products (with batches) and transaction history, returns a
/// flattened, severity-sorted list of RecommendationDto.
///
/// Why a static engine instead of a DI service:
///   The engine has no dependencies. Loading data is the query's job. This
///   makes the engine trivially unit-testable — you can hand-build a couple
///   of products and assert which recommendations come out.
///
/// Adding a new rule:
///   1. Add a private static method that yields zero or more RecommendationDto.
///   2. Call it from Run(). The ordering inside Run() determines tie-break order
///      *within* the same severity.
/// </summary>
public static class RecommendationEngine
{
    // ─── Tunable thresholds. Centralized so they're easy to tweak later. ──
    private const int ExpiringDangerDays = 3;   // ≤ 3 days → danger
    private const int ExpiringWarningDays = 7;   // ≤ 7 days → warning
    private const int DeadStockDays = 30;        // 0 movement for 30d on positive inventory
    private const decimal StockoutDangerDaysHorizon = 5m;
    private const decimal StockoutWarningDaysHorizon = 10m;
    private const int VelocityWindowDays = 30;    // look-back used by stockout-rate rule
    private const int MaxRecommendations = 20;    // hard cap so the UI doesn't drown

    /// <summary>
    /// Generate the recommendation list for "now". Caller passes the live
    /// product+batch snapshot plus all OUT transactions in the velocity window.
    /// </summary>
    public static List<RecommendationDto> Run(
        DateTime nowUtc,
        IReadOnlyList<Product> productsWithBatches,
        IReadOnlyList<Transaction> recentOutTransactions)
    {
        var recs = new List<RecommendationDto>();

        // Group OUT transactions by ProductId once so each rule that needs
        // velocity data is O(1) per product instead of O(N) scans.
        var outByProduct = recentOutTransactions
            .GroupBy(t => t.ProductId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var p in productsWithBatches)
        {
            var batches = p.StockBatches ?? new List<StockBatch>();
            var positiveBatches = batches.Where(b => b.Quantity > 0).ToList();
            var totalQty = positiveBatches.Sum(b => b.Quantity);

            outByProduct.TryGetValue(p.Id, out var outs);
            outs ??= new List<Transaction>();

            // Rules — each returns 0..1 rec for the product.
            var expiring = ExpirationRule(p, positiveBatches, nowUtc);
            if (expiring != null) recs.Add(expiring);

            var stockout = StockoutVelocityRule(p, totalQty, outs, nowUtc);
            if (stockout != null) recs.Add(stockout);

            var dead = DeadStockRule(p, totalQty, outs, nowUtc);
            if (dead != null) recs.Add(dead);

            var reorder = ReorderRule(p, totalQty);
            if (reorder != null) recs.Add(reorder);
        }

        // ─── Sort: danger first, then warning, then info, then success. ──
        // Inside a severity, sort by DaysHorizon ascending (most urgent first),
        // putting nulls at the end.
        return recs
            .OrderBy(r => SeverityOrder(r.Severity))
            .ThenBy(r => r.DaysHorizon ?? int.MaxValue)
            .ThenBy(r => r.ProductName)
            .Take(MaxRecommendations)
            .ToList();
    }

    private static int SeverityOrder(string s) => s switch
    {
        "danger" => 0,
        "warning" => 1,
        "info" => 2,
        "success" => 3,
        _ => 4
    };

    // ───────────────────────────────────────────────────────────────────────
    //  RULE 1 — ExpirationRule
    //  Surface the closest-expiring batch per product. Tier by days remaining.
    // ───────────────────────────────────────────────────────────────────────
    private static RecommendationDto? ExpirationRule(
        Product p,
        List<StockBatch> positiveBatches,
        DateTime nowUtc)
    {
        var nearest = positiveBatches
            .OrderBy(b => b.ExpirationDate)
            .FirstOrDefault();
        if (nearest == null) return null;

        var daysToExp = (int)Math.Floor((nearest.ExpirationDate - nowUtc).TotalDays);

        // Already expired → still surface so the user clears it
        if (daysToExp < 0)
        {
            return new RecommendationDto
            {
                Id = "expiring:" + p.Id,
                Type = "expiring",
                Severity = "danger",
                ProductId = p.Id,
                ProductName = p.Name ?? string.Empty,
                Title = (p.Name ?? "Ürün") + " süresi geçti",
                Body = $"En eski parti {-daysToExp} gün önce sona erdi. {nearest.Quantity} {UnitLabel(p.Unit)} hâlâ rafta — stoktan çıkar.",
                DaysHorizon = daysToExp,
                Quantity = nearest.Quantity,
                ActionLabel = "Stoktan çıkar"
            };
        }

        if (daysToExp <= ExpiringDangerDays)
        {
            return new RecommendationDto
            {
                Id = "expiring:" + p.Id,
                Type = "expiring",
                Severity = "danger",
                ProductId = p.Id,
                ProductName = p.Name ?? string.Empty,
                Title = (p.Name ?? "Ürün") + $" {daysToExp} gün içinde sona eriyor",
                Body = $"{nearest.Quantity} {UnitLabel(p.Unit)} parti bitiş tarihi: {nearest.ExpirationDate:dd MMM yyyy}. Önceliklendir.",
                DaysHorizon = daysToExp,
                Quantity = nearest.Quantity,
                ActionLabel = "Hızlı tüket"
            };
        }

        if (daysToExp <= ExpiringWarningDays)
        {
            return new RecommendationDto
            {
                Id = "expiring:" + p.Id,
                Type = "expiring",
                Severity = "warning",
                ProductId = p.Id,
                ProductName = p.Name ?? string.Empty,
                Title = (p.Name ?? "Ürün") + $" {daysToExp} gün içinde sona eriyor",
                Body = $"{nearest.Quantity} {UnitLabel(p.Unit)} parti son kullanma: {nearest.ExpirationDate:dd MMM yyyy}.",
                DaysHorizon = daysToExp,
                Quantity = nearest.Quantity,
                ActionLabel = "Detay"
            };
        }

        return null;
    }

    // ───────────────────────────────────────────────────────────────────────
    //  RULE 2 — StockoutVelocityRule
    //  Predict days-until-stockout from last 30d average daily consumption.
    //  Skip products with no consumption history (we'd produce noise).
    // ───────────────────────────────────────────────────────────────────────
    private static RecommendationDto? StockoutVelocityRule(
        Product p,
        decimal totalQty,
        List<Transaction> outs,
        DateTime nowUtc)
    {
        if (totalQty <= 0) return null;
        if (outs.Count == 0) return null;

        var consumed30d = outs.Sum(t => t.Quantity);
        if (consumed30d <= 0) return null;

        var avgPerDay = consumed30d / VelocityWindowDays;
        if (avgPerDay <= 0) return null;

        var daysRemaining = totalQty / avgPerDay;

        if (daysRemaining > StockoutWarningDaysHorizon) return null;

        var severity = daysRemaining <= StockoutDangerDaysHorizon ? "danger" : "warning";
        var daysInt = (int)Math.Floor(daysRemaining);

        return new RecommendationDto
        {
            Id = "stockout:" + p.Id,
            Type = "stockout",
            Severity = severity,
            ProductId = p.Id,
            ProductName = p.Name ?? string.Empty,
            Title = (p.Name ?? "Ürün") + $" ~{daysInt} gün içinde tükeniyor",
            Body = $"Son {VelocityWindowDays} günde günde ortalama {Math.Round(avgPerDay, 2)} {UnitLabel(p.Unit)} tüketildi. Şu an stokta {totalQty} {UnitLabel(p.Unit)}.",
            DaysHorizon = daysInt,
            Quantity = totalQty,
            ActionLabel = "Sipariş ver"
        };
    }

    // ───────────────────────────────────────────────────────────────────────
    //  RULE 3 — DeadStockRule
    //  Positive inventory but no OUT transactions in look-back window.
    // ───────────────────────────────────────────────────────────────────────
    private static RecommendationDto? DeadStockRule(
        Product p,
        decimal totalQty,
        List<Transaction> outs,
        DateTime nowUtc)
    {
        if (totalQty <= 0) return null;
        if (outs.Any(t => t.TransactionDate >= nowUtc.AddDays(-DeadStockDays))) return null;

        return new RecommendationDto
        {
            Id = "deadstock:" + p.Id,
            Type = "deadstock",
            Severity = "info",
            ProductId = p.Id,
            ProductName = p.Name ?? string.Empty,
            Title = (p.Name ?? "Ürün") + $" {DeadStockDays}+ gündür hareketsiz",
            Body = $"Stokta {totalQty} {UnitLabel(p.Unit)} var ama son {DeadStockDays} günde hiç çıkış yok. Etiketleme veya kampanya düşün.",
            DaysHorizon = DeadStockDays,
            Quantity = totalQty,
            ActionLabel = "İncele"
        };
    }

    // ───────────────────────────────────────────────────────────────────────
    //  RULE 4 — ReorderRule
    //  Total qty fell below product's MinStockLevel. Independent from velocity
    //  rule — a brand-new product can hit reorder threshold without history.
    // ───────────────────────────────────────────────────────────────────────
    private static RecommendationDto? ReorderRule(Product p, decimal totalQty)
    {
        if (p.MinStockLevel <= 0) return null;
        if (totalQty <= 0) return null;        // covered by stockout severity below
        if (totalQty >= p.MinStockLevel) return null;

        return new RecommendationDto
        {
            Id = "reorder:" + p.Id,
            Type = "reorder",
            Severity = "warning",
            ProductId = p.Id,
            ProductName = p.Name ?? string.Empty,
            Title = (p.Name ?? "Ürün") + " yeniden sipariş eşiğinde",
            Body = $"Stok {totalQty} {UnitLabel(p.Unit)} ({p.MinStockLevel} minimumun altında). Tedarikçiye haber ver.",
            DaysHorizon = null,
            Quantity = totalQty,
            ActionLabel = "Sipariş ver"
        };
    }

    private static string UnitLabel(Unit u) => u switch
    {
        Unit.Litre => "L",
        Unit.KG => "kg",
        Unit.Piece => "adet",
        _ => string.Empty
    };
}
