namespace NutriStock.Application.DTOs;

public class ProductDto
{
    public Guid Id { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal MinStockLevel { get; set; }
    // �stersen buraya da ekleyebilirsin: public string Location { get; set; }
}

public class InventoryItemDto
{
    public Guid Id { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal TotalQuantity { get; set; }
    public DateTime? NearestExpirationDate { get; set; }

    // Legacy free-text location stored on the Product entity itself.
    // Kept for backwards compatibility with older mobile builds.
    public string Location { get; set; } = string.Empty;

    // ─── Phase 1 additions: surface the actual physical storage ───
    // These come from the nearest-expiration batch's Shelf -> Warehouse
    // so the mobile UI can show users exactly where to find an item.
    public string WarehouseName { get; set; } = string.Empty;
    public string ShelfCode { get; set; } = string.Empty;
    public int BatchCount { get; set; }

    // ─── Sprint 8: mechanical / industrial catalogue fields ───
    // All optional. Returned as empty strings (not null) so the mobile UI
    // can render conditionally with simple truthy checks.
    public decimal MinStockLevel { get; set; }
    public string? Sku           { get; set; }
    public string? Brand         { get; set; }
    public string? Category      { get; set; }
    public string? Subcategory   { get; set; }
    public string? MaterialType  { get; set; }
    public string? Specification { get; set; }
    public string? Description   { get; set; }

    // ─── Faz 1 (Sprint 1C): ürün fotoğrafı ───
    // true → istemci GET /api/Inventory/{id}/image ile görüntüyü çeker.
    public bool HasImage { get; set; }
}

/// <summary>
/// Lightweight DTO used to populate the AddStockScreen Location autocomplete.
/// Returned by GET /api/Inventory/locations.
/// </summary>
public class LocationDto
{
    public string ShelfCode { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;

    // ─── Faz 1 (Sprint 1B): kimlikler — transfer/stok girişi seçicileri
    // ID ile çalışır; eski istemciler bu alanları görmezden gelir.
    public Guid ShelfId { get; set; }
    public Guid WarehouseId { get; set; }
}