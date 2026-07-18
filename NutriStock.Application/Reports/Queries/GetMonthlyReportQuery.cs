using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Reports.Queries;

/// <summary>
/// Returns the monthly Z-Report for the given Year+Month.
/// Defaults to the current calendar month (UTC) when omitted.
///
/// Why a record + nullable fields:
///   Mobile sends an explicit year/month when the user picks one in the month
///   navigator, but the very first load (and scheduled tasks) want "this month
///   so far" without having to compute the date on the client.
/// </summary>
public record GetMonthlyReportQuery(int? Year, int? Month) : IRequest<MonthlyReportDto>;

public class GetMonthlyReportQueryHandler
    : IRequestHandler<GetMonthlyReportQuery, MonthlyReportDto>
{
    // Same threshold as Dashboard so the "low stock" number doesn't disagree
    // between the two screens. Hard-coded for now; will move to settings in 5C.
    private const decimal LowStockThreshold = 10m;

    // Tops list size — keep small so the mobile card UI fits without scrolling.
    private const int TopN = 5;

    private readonly IApplicationDbContext _db;

    public GetMonthlyReportQueryHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<MonthlyReportDto> Handle(
        GetMonthlyReportQuery request,
        CancellationToken cancellationToken)
    {
        // ─── Resolve the period ────────────────────────────────────────────
        // We anchor everything in UTC because EF stores DateTime as timestamptz
        // and we don't want DST/timezone drift to put a transaction in the
        // wrong month at month boundaries.
        var now = DateTime.UtcNow;
        var year = request.Year ?? now.Year;
        var month = request.Month ?? now.Month;

        // Defensive: clamp obviously invalid month so a bogus query string
        // can't produce a 500 from DateTime ctor.
        if (month < 1 || month > 12) month = now.Month;
        if (year < 2000 || year > 2100) year = now.Year;

        var periodStart = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var periodEnd = periodStart.AddMonths(1);  // exclusive upper bound
        var daysInMonth = DateTime.DaysInMonth(year, month);

        // Turkish month label — matches the rest of the UI's language.
        var trCulture = CultureInfo.GetCultureInfo("tr-TR");
        var periodLabel = $"{trCulture.DateTimeFormat.GetMonthName(month)} {year}";

        // ─── PURCHASES (Ne aldık?) ─────────────────────────────────────────
        // We use Transactions IN rows (not StockBatches directly) because:
        //   1. Manual +N adjustments via /adjust also count as purchases.
        //   2. Snapshotted UnitPriceAtTransaction means later price edits
        //      don't retroactively change a closed month's report.
        var inTransactionsRaw = await _db.Transactions
            .AsNoTracking()
            .Where(t => t.TransactionType == TransactionType.IN
                     && t.TransactionDate >= periodStart
                     && t.TransactionDate < periodEnd)
            .Select(t => new
            {
                t.ProductId,
                t.Quantity,
                t.UnitPriceAtTransaction,
                t.TransactionDate
            })
            .ToListAsync(cancellationToken);

        // ─── CONSUMPTION (Ne harcadık?) ────────────────────────────────────
        var outTransactionsRaw = await _db.Transactions
            .AsNoTracking()
            .Where(t => t.TransactionType == TransactionType.OUT
                     && t.TransactionDate >= periodStart
                     && t.TransactionDate < periodEnd)
            .Select(t => new
            {
                t.ProductId,
                t.Quantity,
                t.UnitPriceAtTransaction,
                t.TransactionDate
            })
            .ToListAsync(cancellationToken);

        // Product lookup for names + units. One query, used by both top-N
        // lists and the live-inventory snapshot. We pull everything because
        // the dataset is small at this scale and the report is bounded.
        var products = await _db.Products
            .AsNoTracking()
            .Include(p => p.StockBatches)
            .ToListAsync(cancellationToken);
        var productById = products.ToDictionary(p => p.Id);

        // ─── Aggregate purchases ───────────────────────────────────────────
        decimal totalPurchaseValue = 0m;
        decimal totalPurchaseQty = 0m;
        foreach (var t in inTransactionsRaw)
        {
            totalPurchaseValue += t.Quantity * t.UnitPriceAtTransaction;
            totalPurchaseQty += t.Quantity;
        }

        var topPurchased = inTransactionsRaw
            .GroupBy(t => t.ProductId)
            .Select(g =>
            {
                var product = productById.TryGetValue(g.Key, out var p) ? p : null;
                return new ReportProductLineDto
                {
                    ProductId = g.Key,
                    ProductName = product?.Name ?? "(silinmiş ürün)",
                    Unit = product?.Unit.ToString() ?? string.Empty,
                    Quantity = g.Sum(t => t.Quantity),
                    Value = g.Sum(t => t.Quantity * t.UnitPriceAtTransaction)
                };
            })
            .OrderByDescending(line => line.Value)
            .Take(TopN)
            .ToList();

        // ─── Aggregate consumption ─────────────────────────────────────────
        decimal totalConsumptionValue = 0m;
        decimal totalConsumptionQty = 0m;
        foreach (var t in outTransactionsRaw)
        {
            totalConsumptionValue += t.Quantity * t.UnitPriceAtTransaction;
            totalConsumptionQty += t.Quantity;
        }

        var topConsumed = outTransactionsRaw
            .GroupBy(t => t.ProductId)
            .Select(g =>
            {
                var product = productById.TryGetValue(g.Key, out var p) ? p : null;
                return new ReportProductLineDto
                {
                    ProductId = g.Key,
                    ProductName = product?.Name ?? "(silinmiş ürün)",
                    Unit = product?.Unit.ToString() ?? string.Empty,
                    Quantity = g.Sum(t => t.Quantity),
                    Value = g.Sum(t => t.Quantity * t.UnitPriceAtTransaction)
                };
            })
            .OrderByDescending(line => line.Value)
            .Take(TopN)
            .ToList();

        // ─── Inventory snapshot (current state) ────────────────────────────
        decimal currentInventoryValue = 0m;
        int inStockProductCount = 0;
        int lowStockProductCount = 0;
        foreach (var p in products)
        {
            if (p.StockBatches == null) continue;
            var totalQty = p.StockBatches.Sum(b => b.Quantity);
            currentInventoryValue += totalQty * p.UnitPrice;

            if (totalQty > 0) inStockProductCount++;
            if (totalQty > 0 && totalQty < LowStockThreshold) lowStockProductCount++;
        }

        var soonCutoff = now.AddDays(7);
        int expiringSoon = products
            .SelectMany(p => p.StockBatches ?? Enumerable.Empty<StockBatch>())
            .Count(b => b.Quantity > 0
                     && b.ExpirationDate >= now
                     && b.ExpirationDate <= soonCutoff);

        // ─── Daily series for the in-screen chart ──────────────────────────
        // We initialize a zero-filled series so days with no activity still
        // render on the x-axis (otherwise a 30-day month with 3 events would
        // produce a 3-point chart that looks broken).
        var purchaseByDay = inTransactionsRaw
            .GroupBy(t => t.TransactionDate.Date)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Quantity * t.UnitPriceAtTransaction));

        var consumptionByDay = outTransactionsRaw
            .GroupBy(t => t.TransactionDate.Date)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Quantity * t.UnitPriceAtTransaction));

        var purchaseSeries = new List<DailyValueDto>(daysInMonth);
        var consumptionSeries = new List<DailyValueDto>(daysInMonth);
        for (int day = 1; day <= daysInMonth; day++)
        {
            var date = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc);
            purchaseSeries.Add(new DailyValueDto
            {
                Date = date,
                Value = purchaseByDay.TryGetValue(date, out var pv) ? pv : 0m
            });
            consumptionSeries.Add(new DailyValueDto
            {
                Date = date,
                Value = consumptionByDay.TryGetValue(date, out var cv) ? cv : 0m
            });
        }

        return new MonthlyReportDto
        {
            Year = year,
            Month = month,
            PeriodLabel = periodLabel,
            GeneratedAt = now,
            Currency = "TRY",

            TotalPurchaseValue = totalPurchaseValue,
            PurchaseBatchCount = inTransactionsRaw.Count,
            TotalPurchaseQuantity = totalPurchaseQty,
            TopPurchasedProducts = topPurchased,

            TotalConsumptionValue = totalConsumptionValue,
            ConsumptionTransactionCount = outTransactionsRaw.Count,
            TotalConsumptionQuantity = totalConsumptionQty,
            TopConsumedProducts = topConsumed,

            CurrentInventoryValue = currentInventoryValue,
            InStockProductCount = inStockProductCount,
            TotalProductCount = products.Count,
            LowStockProductCount = lowStockProductCount,
            ExpiringSoonBatchCount = expiringSoon,

            NetValueChange = totalPurchaseValue - totalConsumptionValue,
            DailyPurchaseSeries = purchaseSeries,
            DailyConsumptionSeries = consumptionSeries
        };
    }
}
