namespace NutriStock.Application.DTOs;

/// <summary>
/// Faz 1 (Sprint 1B) — çoklu depo yüzeyinin veri sözleşmeleri.
/// </summary>
public class WarehouseDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>"Cold" | "Dry" | "Frozen" — string, JSON okunabilirliği için.</summary>
    public string TempType { get; set; } = "Dry";

    public int ShelfCount { get; set; }

    /// <summary>Bu depoda pozitif stoğu olan farklı ürün sayısı.</summary>
    public int ProductCount { get; set; }

    /// <summary>Bu depodaki tüm partilerin toplam miktarı.</summary>
    public decimal TotalQuantity { get; set; }
}

public class ShelfDto
{
    public Guid Id { get; set; }
    public string ShelfCode { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public decimal TotalQuantity { get; set; }
}

/// <summary>
/// Bir ürünün raflara dağılımı — transfer ekranının kaynak seçicisi.
/// GET /api/Inventory/{id}/shelves
/// </summary>
public class ProductShelfDto
{
    public Guid ShelfId { get; set; }
    public string ShelfCode { get; set; } = string.Empty;
    public Guid WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
}
