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

    // ─── Sprint 8: mechanical / industrial fields ───
    // These optional columns let the same NutriStock schema host catalogues
    // from very different industries (mechanical fittings, paint, fasteners,
    // food, etc.) without changing the database every time. All seven are
    // nullable so existing rows are unaffected, and the mobile form keeps
    // them in a collapsible "Detaylar" section to avoid overwhelming gıda
    // sektörü users who don't need them.

    // Internal vendor SKU / part code (e.g. "SİY473", "TEN814"). Distinct
    // from Barcode — barcode is the EAN sticker, Sku is the company's own
    // shelf-level identifier and is unique within the catalogue.
    public string? Sku { get; set; }

    // Manufacturer / brand (e.g. "BOSCH", "MERTKİM", "SCHNEIDER").
    public string? Brand { get; set; }

    // High-level category (e.g. "BOYA", "FİTTİNGS", "CİVATA-SOMUN").
    // Drives grouping and the chip filters on the Inventory screen.
    public string? Category { get; set; }

    // Optional second-level grouping (e.g. "Sentetik Boya", "Çelik Civata").
    public string? Subcategory { get; set; }

    // Material / surface type (e.g. "SİYAH", "GALVANİZ", "KROM", "AHŞAP").
    public string? MaterialType { get; set; }

    // Specification / size description in its natural form
    // (e.g. "2\"", "DN80", "M8x40", "12 KG TENEKE"). Free-text by design
    // because every sector writes it differently.
    public string? Specification { get; set; }

    // Long-form description for catalogue printouts and the product detail
    // screen (e.g. "2½″ siyah manşon, dişli, basınç sınıfı 16 bar").
    public string? Description { get; set; }

    // ─── Faz 1 (Sprint 1C): ürün fotoğrafı ───
    // Diskteki dosya adı (App_Data/product-images/ altında, ör. "{id}.jpg").
    // Görüntüleme yetkili endpoint üzerinden yapılır (GET /api/Inventory/{id}/image),
    // bu yüzden URL değil dosya adı saklanır — depolama yeri değişse kolon değişmez.
    public string? ImageFileName { get; set; }

    // Navigation property — the batches that contain this product.
    public ICollection<StockBatch> StockBatches { get; set; } = new List<StockBatch>();
}
