using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Insights.Services;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Insights.Queries;

/// <summary>
/// Loads "today + 7d + recommendations" for the Dashboard insights pane.
/// Read-only; pulls two queries (transactions + products w/ batches) and runs
/// the rule engine in memory.
///
/// The "30d look-back" used by the velocity rule lives inside this query —
/// the engine doesn't fetch its own data so it stays pure and testable.
/// </summary>
public record GetDailyInsightsQuery : IRequest<DailyInsightsDto>;

public class GetDailyInsightsQueryHandler
    : IRequestHandler<GetDailyInsightsQuery, DailyInsightsDto>
{
    private const int VelocityWindowDays = 30;

    private readonly IApplicationDbContext _db;

    public GetDailyInsightsQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<DailyInsightsDto> Handle(
        GetDailyInsightsQuery request,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var todayStart = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);
        var weekStart = todayStart.AddDays(-7);
        var velocityWindowStart = todayStart.AddDays(-VelocityWindowDays);

        // ─── Transactions in the velocity window (used by engine + counters) ──
        // We pull all rows for the 30-day window once, then split client-side.
        // The dataset is small at our scale; LINQ multi-group avoids 4 round trips.
        var windowTransactions = await _db.Transactions
            .AsNoTracking()
            .Where(t => t.TransactionDate >= velocityWindowStart)
            .ToListAsync(cancellationToken);

        var todayPurchases = windowTransactions
            .Where(t => t.TransactionType == TransactionType.IN && t.TransactionDate >= todayStart)
            .ToList();
        var todayConsumption = windowTransactions
            .Where(t => t.TransactionType == TransactionType.OUT && t.TransactionDate >= todayStart)
            .ToList();
        var weekPurchases = windowTransactions
            .Where(t => t.TransactionType == TransactionType.IN && t.TransactionDate >= weekStart)
            .ToList();
        var weekConsumption = windowTransactions
            .Where(t => t.TransactionType == TransactionType.OUT && t.TransactionDate >= weekStart)
            .ToList();
        var recentOuts = windowTransactions
            .Where(t => t.TransactionType == TransactionType.OUT)
            .ToList();

        var todayPurchaseValue = todayPurchases.Sum(t => t.Quantity * t.UnitPriceAtTransaction);
        var todayConsumptionValue = todayConsumption.Sum(t => t.Quantity * t.UnitPriceAtTransaction);
        var weekPurchaseValue = weekPurchases.Sum(t => t.Quantity * t.UnitPriceAtTransaction);
        var weekConsumptionValue = weekConsumption.Sum(t => t.Quantity * t.UnitPriceAtTransaction);

        // ─── Products + batches snapshot ──────────────────────────────────────
        var products = await _db.Products
            .AsNoTracking()
            .Include(p => p.StockBatches)
            .ToListAsync(cancellationToken);

        // "Products added today" = products with CreatedAt today
        var productsAddedToday = products.Count(p => p.CreatedAt >= todayStart);

        // ─── Run the engine ───────────────────────────────────────────────────
        var recommendations = RecommendationEngine.Run(now, products, recentOuts);

        return new DailyInsightsDto
        {
            Date = todayStart,
            Currency = "TRY",

            TodayPurchaseValue = todayPurchaseValue,
            TodayPurchaseCount = todayPurchases.Count,
            TodayConsumptionValue = todayConsumptionValue,
            TodayConsumptionCount = todayConsumption.Count,
            ProductsAddedToday = productsAddedToday,

            Last7DaysPurchaseValue = weekPurchaseValue,
            Last7DaysConsumptionValue = weekConsumptionValue,

            CriticalAlertCount = recommendations.Count(r => r.Severity == "danger"),
            WarningAlertCount = recommendations.Count(r => r.Severity == "warning"),

            Recommendations = recommendations
        };
    }
}
