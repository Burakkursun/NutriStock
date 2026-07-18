namespace NutriStock.Application.DTOs;

/// <summary>
/// Payload returned by GET /api/Insights/today.
///
/// Two halves:
///   • Numeric deltas    — what's happened *since UTC midnight* + 7d rolling
///                         context so the user can compare today to the week.
///   • Recommendations   — actionable items the engine has detected. Each one
///                         has a severity ("danger" | "warning" | "info" |
///                         "success") so the mobile UI can color-code them
///                         without having to re-classify on the client.
///
/// Designed to be cheap: handler hits the DB twice (transactions + products
/// with batches) and runs all rules in memory.
/// </summary>
public class DailyInsightsDto
{
    public DateTime Date { get; set; }
    public string Currency { get; set; } = "TRY";

    // ─── Today's deltas (UTC) ──────────────────────────────────────────────
    public decimal TodayPurchaseValue { get; set; }
    public int TodayPurchaseCount { get; set; }
    public decimal TodayConsumptionValue { get; set; }
    public int TodayConsumptionCount { get; set; }
    public int ProductsAddedToday { get; set; }

    // ─── 7-day rolling context ─────────────────────────────────────────────
    public decimal Last7DaysPurchaseValue { get; set; }
    public decimal Last7DaysConsumptionValue { get; set; }

    // ─── Health snapshot (used by some recommendation rules + the header) ──
    public int CriticalAlertCount { get; set; }   // danger-severity recs
    public int WarningAlertCount { get; set; }    // warning-severity recs

    // ─── Recommendation feed ───────────────────────────────────────────────
    public List<RecommendationDto> Recommendations { get; set; } = new();
}

/// <summary>
/// One actionable recommendation card.
///
/// The Id is a *stable composite* (rule + productId, when applicable) so that
/// when the mobile UI eventually adds "dismiss this for today" persistence,
/// it has a deterministic key to remember.
/// </summary>
public class RecommendationDto
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;       // "expiring", "stockout", "deadstock", "reorder"
    public string Severity { get; set; } = "info";          // "danger" | "warning" | "info" | "success"

    public Guid? ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;

    /// <summary>Days-until-event (e.g. days to SKT or to stockout). −1 when not applicable.</summary>
    public int? DaysHorizon { get; set; }

    /// <summary>Numeric context: e.g. "5 birim", "12 ürün". Optional.</summary>
    public decimal? Quantity { get; set; }

    /// <summary>Suggested label for the action button on the card.</summary>
    public string? ActionLabel { get; set; }
}
