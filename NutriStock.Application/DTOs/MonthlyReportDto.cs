namespace NutriStock.Application.DTOs;

/// <summary>
/// Z-Report for a single calendar month. Powers GET /api/Reports/monthly and
/// the mobile "Aylık Z-Raporu" screen.
///
/// Three sections answer the professor's three questions:
///   1. Purchases    → "Bu ay ne aldık?"  (Σ PurchasePrice × Quantity for batches received)
///   2. Consumption  → "Ne harcadık?"     (Σ UnitPriceAtTransaction × Quantity for OUT transactions)
///   3. Inventory    → "Ne durumdayız?"   (current value snapshot at time of report)
///
/// Plus a NetMovement field (Purchases − Consumption) so the user can see
/// whether the month was net-acquisition or net-depletion.
/// </summary>
public class MonthlyReportDto
{
    // ─── Period identifiers ────────────────────────────────────────────────
    public int Year { get; set; }
    public int Month { get; set; }
    public string PeriodLabel { get; set; } = string.Empty;  // e.g. "Mayıs 2026"
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string Currency { get; set; } = "TRY";

    // ─── 1) PURCHASES (Ne aldık?) ──────────────────────────────────────────
    /// <summary>Σ(batch.Quantity × batch.PurchasePrice) for batches ReceivedDate in month.</summary>
    public decimal TotalPurchaseValue { get; set; }
    /// <summary>How many distinct batches landed this month.</summary>
    public int PurchaseBatchCount { get; set; }
    /// <summary>Total units (Σ Quantity) acquired this month.</summary>
    public decimal TotalPurchaseQuantity { get; set; }
    /// <summary>Up to 5 products that consumed the most spend this month.</summary>
    public List<ReportProductLineDto> TopPurchasedProducts { get; set; } = new();

    // ─── 2) CONSUMPTION (Ne harcadık?) ─────────────────────────────────────
    /// <summary>Σ(transaction.Quantity × UnitPriceAtTransaction) for OUT rows in month.</summary>
    public decimal TotalConsumptionValue { get; set; }
    /// <summary>How many OUT transaction rows this month.</summary>
    public int ConsumptionTransactionCount { get; set; }
    /// <summary>Total units removed from inventory this month.</summary>
    public decimal TotalConsumptionQuantity { get; set; }
    /// <summary>Up to 5 products by spend that left the warehouse this month.</summary>
    public List<ReportProductLineDto> TopConsumedProducts { get; set; } = new();

    // ─── 3) INVENTORY STATUS (Ne durumdayız?) ──────────────────────────────
    /// <summary>Live value snapshot: Σ(batch.Quantity × product.UnitPrice).</summary>
    public decimal CurrentInventoryValue { get; set; }
    /// <summary>Distinct products with at least one positive batch.</summary>
    public int InStockProductCount { get; set; }
    /// <summary>Total products in the catalog (incl. soft-deleted).</summary>
    public int TotalProductCount { get; set; }
    /// <summary>Products with positive total stock strictly less than threshold.</summary>
    public int LowStockProductCount { get; set; }
    /// <summary>Batches with ExpirationDate within next 7 days from GeneratedAt.</summary>
    public int ExpiringSoonBatchCount { get; set; }

    // ─── 4) NET MOVEMENT + DAILY TREND ─────────────────────────────────────
    /// <summary>TotalPurchaseValue − TotalConsumptionValue. Positive = net buying month.</summary>
    public decimal NetValueChange { get; set; }
    /// <summary>Daily purchase value series for the month (length = days in month).</summary>
    public List<DailyValueDto> DailyPurchaseSeries { get; set; } = new();
    /// <summary>Daily consumption value series, same length and order as DailyPurchaseSeries.</summary>
    public List<DailyValueDto> DailyConsumptionSeries { get; set; } = new();
}

/// <summary>
/// A single product row in the top-N purchased/consumed lists.
/// </summary>
public class ReportProductLineDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Value { get; set; }
}

/// <summary>
/// One point in the daily-trend chart shown on the Z-Report.
/// </summary>
public class DailyValueDto
{
    public DateTime Date { get; set; }
    public decimal Value { get; set; }
}
