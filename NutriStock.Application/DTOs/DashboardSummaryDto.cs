namespace NutriStock.Application.DTOs;

/// <summary>
/// Snapshot returned by GET /api/Dashboard/summary. Powers the mobile
/// Dashboard tab — every field maps directly to a visible UI element.
/// </summary>
public class DashboardSummaryDto
{
    /// <summary>Sum across all in-stock batches of (Quantity * Product.UnitPrice).</summary>
    public decimal TotalInventoryValue { get; set; }

    /// <summary>Currency code used for client-side formatting (default: TRY → ₺).</summary>
    public string Currency { get; set; } = "TRY";

    /// <summary>Total number of distinct products currently in the system.</summary>
    public int TotalProductCount { get; set; }

    /// <summary>Distinct shelf locations that currently hold any in-stock batch.</summary>
    public int ActiveLocationsCount { get; set; }

    /// <summary>Products with total stock strictly less than 10 units.</summary>
    public List<LowStockProductDto> LowStockProducts { get; set; } = new();
}

public class LowStockProductDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal TotalQuantity { get; set; }
    public string ShelfCode { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
}
