using System;
using System.Collections.Generic;

namespace NutriStock.Domain.Entities;

public class Product
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string Barcode { get; set; }
    public NutriStock.Domain.Enums.Unit Unit { get; set; }
    public int MinStockLevel { get; set; }
    public DateTime CreatedAt { get; set; }

    // Free-text legacy location kept for backwards compatibility with older
    // clients that read Product.Location directly (newer clients read the
    // joined Shelf/Warehouse data via InventoryItemDto).
    public string Location { get; set; }

    // ─── Sprint 3 addition ───
    // Per-unit price used to compute Total Inventory Value on the Dashboard.
    // Default is 0 so existing rows and clients that omit the field are safe.
    // Stored as decimal to avoid floating-point drift on financial sums.
    public decimal UnitPrice { get; set; }

    // Navigation property — the batches that contain this product.
    public ICollection<StockBatch> StockBatches { get; set; } = new List<StockBatch>();
}
