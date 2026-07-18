using ClosedXML.Excel;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;
// Disambiguate: MediatR also defines a Unit type; alias the Domain one
// so the per-line unit parsing below is unambiguous.
using DomainUnit = NutriStock.Domain.Enums.Unit;

namespace NutriStock.Application.Inventory.Commands;

// ─────────────────────────────────────────────────────────────────
// Sprint 9 — bulk import inventory from an Excel workbook
//
// Real customers don't type 1818 products one by one — they already have an
// Excel sheet that their warehouse staff has been maintaining for years.
// This command takes the raw bytes of an .xlsx file, parses the master
// "Stok Tablosu" sheet (or whatever the user picked), and upserts every
// row into the Products table.
//
// Column detection is "header-based and tolerant": instead of requiring a
// strict column order we look at the header row and match against a list
// of known Turkish / English aliases. Missing columns are skipped, which
// means the same code path supports the mekanik firm's 19-column layout,
// the eczane's 8-column layout, and the gıda firm's 5-column layout
// without per-customer code.
//
// Upsert semantics:
//   • Match key — Sku (preferred) then Barcode (fallback).
//   • Existing  — overwrite only fields whose Excel cell is non-empty.
//   • New       — create Product + a StockBatch carrying the "KALAN STOK"
//                 value so the new product immediately has a non-zero
//                 on-hand quantity.
//
// The handler returns a result envelope with row-level counts so the UI
// can render a "327 yeni, 45 güncellendi, 12 hata" summary.
// ─────────────────────────────────────────────────────────────────

public class ImportInventoryCommand : IRequest<ImportInventoryResult>
{
    /// <summary>Raw bytes of the .xlsx file uploaded by the user.</summary>
    public byte[] FileBytes { get; set; } = Array.Empty<byte>();

    /// <summary>
    /// Optional sheet name to import from. When null/empty, the handler
    /// picks the first sheet that looks like a product master (presence
    /// of a Name-like and Quantity-like header).
    /// </summary>
    public string? SheetName { get; set; }
}

public class ImportInventoryResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string SheetUsed { get; set; } = string.Empty;
    public int RowsRead { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class ImportInventoryCommandHandler
    : IRequestHandler<ImportInventoryCommand, ImportInventoryResult>
{
    private readonly IApplicationDbContext _db;

    public ImportInventoryCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    // Header aliases — every key in this dictionary maps to a logical field;
    // the value is a list of header strings that should be matched against
    // (case-insensitive, trimmed, accents-aware). The order inside the list
    // is "most specific first" so "KALAN STOK" beats plain "STOK".
    private static readonly Dictionary<string, string[]> HeaderAliases = new()
    {
        ["Sku"]           = new[] { "MALZEME KODU", "ÜRÜN KODU", "URUN KODU", "STOK KODU", "SKU", "KOD" },
        ["Barcode"]       = new[] { "BARKOD", "BARCODE", "EAN" },
        ["Name"]          = new[] { "MALZEME ADI", "MALZEME ADI 2", "ÜRÜN ADI", "URUN ADI", "ÜRÜN", "URUN", "ÜRÜN DETAYLI", "NAME" },
        ["Brand"]         = new[] { "MARKA", "BRAND" },
        ["Category"]      = new[] { "GRUP", "KATEGORI", "KATEGORİ", "CATEGORY" },
        ["Subcategory"]   = new[] { "ALT GRUP", "ALT KATEGORI", "ALT KATEGORİ", "SUBCATEGORY" },
        ["MaterialType"]  = new[] { "MALZEME TIP", "MALZEME TİP", "TİP", "TIP", "MATERIAL TYPE", "MATERIAL" },
        ["Specification"] = new[] { "ÖLÇÜ", "OLCU", "EBAT", "SPECIFICATION", "SPEC", "SIZE" },
        ["Description"]   = new[] { "ACIKLAMA", "AÇIKLAMA", "DESCRIPTION", "NOTES", "ÜRÜN DETAYLI" },
        ["Location"]      = new[] { "MALZEMEADRES", "MALZEME ADRES", "ADRES", "RAF", "KONUM", "LOCATION", "SHELF" },
        ["Quantity"]      = new[] { "KALAN STOK", "TOPLAM STOK", "STOK", "ADET", "MİKTAR", "MIKTAR", "QUANTITY", "STOCK" },
        ["Unit"]          = new[] { "MIKTAR CINSI", "MİKTAR CİNSİ", "BIRIM", "BİRİM", "UNIT" },
        ["UnitPrice"]     = new[] { "BIRIM FIYAT", "BİRİM FİYAT", "FIYAT", "FİYAT", "PRICE", "UNIT PRICE" },
        ["MinStockLevel"] = new[] { "MIN STOK", "MİN STOK", "MIN STOCK", "MINSTOCK" },
    };

    public async Task<ImportInventoryResult> Handle(
        ImportInventoryCommand request,
        CancellationToken cancellationToken)
    {
        var result = new ImportInventoryResult();

        if (request.FileBytes == null || request.FileBytes.Length == 0)
        {
            result.Success = false;
            result.Message = "Dosya boş veya alınamadı.";
            return result;
        }

        using var stream = new MemoryStream(request.FileBytes);
        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(stream);
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Message = "Excel açılamadı: " + ex.Message;
            return result;
        }

        // ─── Pick the sheet ───
        IXLWorksheet? ws = null;
        if (!string.IsNullOrWhiteSpace(request.SheetName))
        {
            ws = workbook.Worksheets.FirstOrDefault(s =>
                string.Equals(s.Name?.Trim(), request.SheetName?.Trim(),
                    StringComparison.OrdinalIgnoreCase));
        }
        if (ws == null)
        {
            // Auto-pick — strongly prefer master-product sheets ("Stok Tablosu",
            // "STOK", "Catalog") over transaction/movement sheets ("İrsaliye
            // Giriş", "Stok Çıkış") which often look like product lists too but
            // have duplicate rows per delivery. Score every candidate sheet and
            // pick the highest scorer.
            //
            // Score = +10 if sheet name contains "STOK TABLO" / "STOK" / "MASTER"
            //          +5 if it has both Name and Quantity columns
            //          +2 if it has Sku/MalzemeKodu column
            //          +1 per "catalog-ish" column (Brand, Category, MaterialType,
            //          Specification — these never appear in transaction sheets)
            //          −5 if name contains "ÇIKIŞ" / "GIRIŞ" / "İRSALIYE" / "HAREKET"
            //              (movement sheets)
            IXLWorksheet? best = null;
            int bestScore = -1;
            foreach (var candidate in workbook.Worksheets)
            {
                var headers = ReadHeaderRow(candidate);
                if (headers.Count == 0) continue;

                bool hasName     = ResolveColumn(headers, HeaderAliases["Name"])     > 0;
                bool hasQuantity = ResolveColumn(headers, HeaderAliases["Quantity"]) > 0;
                if (!hasName || !hasQuantity) continue;

                int score = 5;
                var nameUpper = (candidate.Name ?? string.Empty)
                    .ToUpperInvariant().Replace("İ", "I");
                if (nameUpper.Contains("STOK TABLO") || nameUpper.Contains("CATALOG") ||
                    nameUpper.Contains("MASTER") || nameUpper.Contains("URUN LISTE"))
                    score += 10;
                else if (nameUpper.Contains("STOK"))
                    score += 6;

                if (ResolveColumn(headers, HeaderAliases["Sku"])           > 0) score += 2;
                if (ResolveColumn(headers, HeaderAliases["Brand"])         > 0) score += 1;
                if (ResolveColumn(headers, HeaderAliases["Category"])      > 0) score += 1;
                if (ResolveColumn(headers, HeaderAliases["MaterialType"])  > 0) score += 1;
                if (ResolveColumn(headers, HeaderAliases["Specification"]) > 0) score += 1;

                // Penalize transaction/movement sheets
                if (nameUpper.Contains("CIKIS") || nameUpper.Contains("GIRIS") ||
                    nameUpper.Contains("IRSALIYE") || nameUpper.Contains("HAREKET") ||
                    nameUpper.Contains("IADE"))
                    score -= 8;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            ws = best;
        }
        if (ws == null)
        {
            result.Success = false;
            result.Message = "Uygun bir sayfa bulunamadı. Ürün listesi olan bir sheet'i seçin (örn. 'Stok Tablosu').";
            return result;
        }
        result.SheetUsed = ws.Name;

        // ─── Map headers → column numbers ───
        var headerRow = ReadHeaderRow(ws);
        var columns = new Dictionary<string, int>();
        foreach (var (key, aliases) in HeaderAliases)
        {
            int col = ResolveColumn(headerRow, aliases);
            if (col > 0) columns[key] = col;
        }

        if (!columns.ContainsKey("Name"))
        {
            result.Success = false;
            result.Message = "Ürün adı sütunu (MALZEME ADI / ÜRÜN ADI) bulunamadı.";
            return result;
        }

        // ─── Ensure we have a Warehouse + Shelf to attach batches to ───
        var warehouse = await _db.Warehouses.FirstOrDefaultAsync(cancellationToken);
        if (warehouse == null)
        {
            warehouse = new Warehouse
            {
                Id = Guid.NewGuid(),
                Name = "Ana Depo",
                TempType = TempType.Dry
            };
            _db.Warehouses.Add(warehouse);
        }

        // Lookup tables to make per-row work O(1) instead of an EF round-trip.
        var existingBySku     = await _db.Products
            .Where(p => p.Sku != null)
            .ToDictionaryAsync(p => p.Sku!, p => p, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var existingByBarcode = await _db.Products
            .ToDictionaryAsync(p => p.Barcode, p => p, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var shelvesByCode = await _db.Shelves
            .ToDictionaryAsync(s => s.ShelfCode, s => s, StringComparer.OrdinalIgnoreCase, cancellationToken);

        // ─── Iterate data rows ───
        int firstDataRow = 2; // header is row 1 by convention
        int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;

        var systemStaffId = await SystemStaff.GetOrCreateAsync(_db, cancellationToken);

        for (int r = firstDataRow; r <= lastRow; r++)
        {
            string? GetCell(string key)
            {
                if (!columns.ContainsKey(key)) return null;
                var v = ws.Cell(r, columns[key]).GetString();
                v = v?.Trim();
                return string.IsNullOrWhiteSpace(v) ? null : v;
            }

            decimal GetDecimal(string key, decimal fallback = 0m)
            {
                if (!columns.ContainsKey(key)) return fallback;
                var cell = ws.Cell(r, columns[key]);
                try
                {
                    if (cell.TryGetValue(out double dbl)) return (decimal)dbl;
                }
                catch { /* ignore */ }
                var s = cell.GetString()?.Trim().Replace(',', '.');
                if (!string.IsNullOrWhiteSpace(s)
                    && decimal.TryParse(s, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out var dec))
                {
                    return dec;
                }
                return fallback;
            }

            try
            {
                var name = GetCell("Name");
                var sku       = GetCell("Sku");
                var barcode   = GetCell("Barcode");

                // Defensive: if Name resolved to the same column as Sku, or the
                // raw value equals the Sku/Barcode, fall back to the Description
                // (ÜRÜN DETAYLI) or MALZEME ADI 2 columns. This rescues files
                // where the primary "Malzeme Adı" column is empty but the
                // detail column holds the actual product description.
                bool nameLooksLikeSku =
                    !string.IsNullOrWhiteSpace(name) &&
                    !string.IsNullOrWhiteSpace(sku) &&
                    string.Equals(name.Trim(), sku.Trim(), StringComparison.OrdinalIgnoreCase);

                if (string.IsNullOrWhiteSpace(name) || nameLooksLikeSku)
                {
                    // Try column called MALZEME ADI 2 (alternate name field)
                    if (columns.TryGetValue("Name", out _) && headerRow != null)
                    {
                        // Look for the "MALZEME ADI 2" header explicitly
                        foreach (var (col, head) in headerRow)
                        {
                            var hn = string.Concat(head.Where(ch => !char.IsWhiteSpace(ch))).ToUpperInvariant();
                            if (hn == "MALZEMEADI2")
                            {
                                var v = ws.Cell(r, col).GetString()?.Trim();
                                if (!string.IsNullOrWhiteSpace(v) &&
                                    !string.Equals(v, sku, StringComparison.OrdinalIgnoreCase))
                                {
                                    name = v;
                                    break;
                                }
                            }
                        }
                    }
                    // Then try Description / ÜRÜN DETAYLI
                    if (string.IsNullOrWhiteSpace(name) || (sku != null && string.Equals(name.Trim(), sku.Trim(), StringComparison.OrdinalIgnoreCase)))
                    {
                        var detail = GetCell("Description");
                        if (!string.IsNullOrWhiteSpace(detail) &&
                            !string.Equals(detail, sku, StringComparison.OrdinalIgnoreCase))
                        {
                            name = detail;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(name))
                {
                    // Skip completely empty rows silently — there are usually a
                    // few blank rows in Excel files. Counted as skipped though
                    // so the user can spot if too many fall in this bucket.
                    result.Skipped++;
                    continue;
                }
                result.RowsRead++;
                // Auto-synthesize a stable barcode when the row has none —
                // we can't insert a NULL barcode (unique key constraint).
                if (string.IsNullOrWhiteSpace(barcode))
                {
                    barcode = !string.IsNullOrWhiteSpace(sku)
                        ? sku
                        : "AUTO-" + Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();
                }

                Product? product = null;
                if (!string.IsNullOrWhiteSpace(sku) && existingBySku.TryGetValue(sku, out var pBySku))
                    product = pBySku;
                else if (existingByBarcode.TryGetValue(barcode, out var pByBar))
                    product = pByBar;

                var unitStr = GetCell("Unit");
                DomainUnit unitParsed = DomainUnit.Piece;
                if (!string.IsNullOrWhiteSpace(unitStr))
                {
                    var u = unitStr.ToLowerInvariant();
                    if      (u.Contains("kg") || u.Contains("kilo"))    unitParsed = DomainUnit.KG;
                    else if (u.Contains("litre") || u.Contains("lt") || u.Contains("l"))
                                                                         unitParsed = DomainUnit.Litre;
                    else if (u.Contains("adet") || u.Contains("piece") || u.Contains("ad"))
                                                                         unitParsed = DomainUnit.Piece;
                }

                var location = GetCell("Location") ?? "Genel";
                var quantity = GetDecimal("Quantity", 0m);
                var unitPrice = GetDecimal("UnitPrice", 0m);
                var minStock  = (int)GetDecimal("MinStockLevel", 5m);

                bool isNew = product == null;
                if (isNew)
                {
                    product = new Product
                    {
                        Id = Guid.NewGuid(),
                        Barcode = barcode!,
                        Name = name!,
                        Unit = unitParsed,
                        MinStockLevel = minStock,
                        Location = location,
                        CreatedAt = DateTime.UtcNow,
                        UnitPrice = unitPrice,

                        Sku           = sku,
                        Brand         = GetCell("Brand"),
                        Category      = GetCell("Category"),
                        Subcategory   = GetCell("Subcategory"),
                        MaterialType  = GetCell("MaterialType"),
                        Specification = GetCell("Specification"),
                        Description   = GetCell("Description")
                    };
                    _db.Products.Add(product);
                    if (!string.IsNullOrWhiteSpace(product.Sku))
                        existingBySku[product.Sku] = product;
                    existingByBarcode[product.Barcode] = product;
                }
                else
                {
                    // Update only non-null cells so a partial row can't blank
                    // out fields that were filled by a previous import.
                    product!.Name = name!;
                    if (unitPrice > 0m)             product.UnitPrice    = unitPrice;
                    if (!string.IsNullOrWhiteSpace(sku))           product.Sku           = sku;
                    var brand         = GetCell("Brand");          if (brand != null)         product.Brand         = brand;
                    var category      = GetCell("Category");       if (category != null)      product.Category      = category;
                    var subcategory   = GetCell("Subcategory");    if (subcategory != null)   product.Subcategory   = subcategory;
                    var materialType  = GetCell("MaterialType");   if (materialType != null)  product.MaterialType  = materialType;
                    var specification = GetCell("Specification");  if (specification != null) product.Specification = specification;
                    var description   = GetCell("Description");    if (description != null)   product.Description   = description;
                    if (unitStr != null)            product.Unit         = unitParsed;
                    if (location != "Genel")        product.Location     = location;
                    if (minStock > 0)               product.MinStockLevel = minStock;
                }

                // ─── Shelf upsert keyed by location string ───
                if (!shelvesByCode.TryGetValue(location, out var shelf))
                {
                    shelf = new Shelf
                    {
                        Id = Guid.NewGuid(),
                        ShelfCode = location,
                        WarehouseId = warehouse.Id
                    };
                    _db.Shelves.Add(shelf);
                    shelvesByCode[location] = shelf;
                }

                // ─── Batch + Transaction (only if Excel row has quantity) ───
                if (quantity > 0m)
                {
                    _db.StockBatches.Add(new StockBatch
                    {
                        Id = Guid.NewGuid(),
                        ProductId = product.Id,
                        ShelfId = shelf.Id,
                        Quantity = quantity,
                        ExpirationDate = DateTime.UtcNow.AddYears(2), // mechanical default
                        ReceivedDate = DateTime.UtcNow,
                        PurchasePrice = unitPrice
                    });
                    _db.Transactions.Add(new Transaction
                    {
                        Id = Guid.NewGuid(),
                        ProductId = product.Id,
                        StaffId = systemStaffId,
                        Quantity = quantity,
                        TransactionType = TransactionType.IN,
                        TransactionDate = DateTime.UtcNow,
                        UnitPriceAtTransaction = unitPrice,
                        Reason = TransactionReason.Initial,
                        Note = "Excel içe aktarma — " + ws.Name
                    });
                }

                if (isNew) result.Created++;
                else       result.Updated++;
            }
            catch (Exception rowEx)
            {
                result.Errors.Add($"Satır {r}: {rowEx.Message}");
                if (result.Errors.Count > 50)
                {
                    // Hard stop on absurdly broken files — protects the DB.
                    result.Errors.Add("Çok fazla hata, içe aktarma durduruldu.");
                    break;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        result.Success = true;
        result.Message = $"{result.Created} yeni ürün, {result.Updated} güncellendi, " +
                         $"{result.Skipped} atlandı, {result.Errors.Count} hata.";
        return result;
    }

    // ────────────────────────────────────────────────────────
    //  Helpers
    // ────────────────────────────────────────────────────────
    private static Dictionary<int, string> ReadHeaderRow(IXLWorksheet ws)
    {
        var headers = new Dictionary<int, string>();
        var firstRow = ws.Row(1);
        int lastCol = firstRow.LastCellUsed()?.Address.ColumnNumber ?? 0;
        for (int c = 1; c <= lastCol; c++)
        {
            var val = ws.Cell(1, c).GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(val))
            {
                headers[c] = val;
            }
        }
        return headers;
    }

    private static int ResolveColumn(Dictionary<int, string> headers, string[] aliases)
    {
        // Case-insensitive, whitespace-collapsed comparison. Aliases tried
        // in order so "KALAN STOK" matches before generic "STOK".
        string Normalize(string s) =>
            string.Concat(s.Where(ch => !char.IsWhiteSpace(ch))).ToUpperInvariant();

        var headersNormalized = headers
            .ToDictionary(kv => kv.Key, kv => Normalize(kv.Value));

        foreach (var alias in aliases)
        {
            var aliasNorm = Normalize(alias);
            foreach (var (col, head) in headersNormalized)
            {
                if (head == aliasNorm) return col;
            }
        }
        // Loose contains-match as a last resort
        foreach (var alias in aliases)
        {
            var aliasNorm = Normalize(alias);
            foreach (var (col, head) in headersNormalized)
            {
                if (head.Contains(aliasNorm)) return col;
            }
        }
        return 0;
    }
}
