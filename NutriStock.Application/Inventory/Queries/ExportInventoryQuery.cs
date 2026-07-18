using ClosedXML.Excel;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Inventory.Queries;

// ─────────────────────────────────────────────────────────────────
// Sprint 14 — export the current inventory snapshot as .xlsx so
// the warehouse manager can attach it to an email, archive it for
// month-end, or hand it to the accountant.
//
// The query honours the same search / filter parameters as the
// regular Inventory list — what you see on the mobile filter is
// what you get in the spreadsheet.
// ─────────────────────────────────────────────────────────────────

public record ExportInventoryQuery(
    string? Search,
    bool LowStockOnly,
    int? ExpiringWithinDays,
    string? ShelfCode
) : IRequest<byte[]>;

public class ExportInventoryQueryHandler : IRequestHandler<ExportInventoryQuery, byte[]>
{
    private readonly IApplicationDbContext _db;
    public ExportInventoryQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<byte[]> Handle(ExportInventoryQuery req, CancellationToken ct)
    {
        // Pull the data — pageSize huge on purpose; we want the full set.
        var q = _db.Products
            .AsNoTracking()
            .Include(p => p.StockBatches)
                .ThenInclude(b => b.Shelf!)
                    .ThenInclude(s => s.Warehouse!)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var s = req.Search.Trim().ToLower();
            q = q.Where(p =>
                p.Name.ToLower().Contains(s)
                || p.Barcode.ToLower().Contains(s)
                || (p.Sku   != null && p.Sku.ToLower().Contains(s))
                || (p.Brand != null && p.Brand.ToLower().Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(req.ShelfCode))
        {
            var code = req.ShelfCode.Trim();
            q = q.Where(p => p.StockBatches.Any(b => b.Shelf != null && b.Shelf.ShelfCode == code));
        }

        var products = await q.OrderBy(p => p.Name).ToListAsync(ct);

        var horizon = req.ExpiringWithinDays.HasValue
            ? (DateTime?)DateTime.UtcNow.AddDays(req.ExpiringWithinDays.Value)
            : null;

        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Envanter");

        // ─── Header row ───
        string[] headers = new[]
        {
            "SKU", "Barkod", "Ürün Adı", "Marka", "Kategori", "Tip", "Ölçü",
            "Birim", "Stok", "En Yakın SKT", "Konum (Depo · Raf)", "Birim Fiyat", "Toplam Değer"
        };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F3EFFA");
            cell.Style.Font.FontColor = XLColor.FromHtml("#4527A0");
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int row = 2;
        foreach (var p in products)
        {
            var totalQty = p.StockBatches?.Sum(b => b.Quantity) ?? 0m;

            // Apply low-stock filter post-fetch since MinStockLevel is on Product
            // (avoids an extra DB roundtrip for the rare case).
            if (req.LowStockOnly && !(totalQty <= p.MinStockLevel)) continue;

            DateTime? nearest = null;
            string location = "";
            if (p.StockBatches != null)
            {
                var batches = p.StockBatches.Where(b => b.Quantity > 0)
                                            .OrderBy(b => b.ExpirationDate).ToList();
                if (batches.Count > 0)
                {
                    var head = batches[0];
                    nearest = head.ExpirationDate;
                    var wh = head.Shelf?.Warehouse?.Name ?? "";
                    var sh = head.Shelf?.ShelfCode ?? "";
                    if (!string.IsNullOrWhiteSpace(wh) && !string.IsNullOrWhiteSpace(sh))
                        location = wh + " · " + sh;
                    else
                        location = wh + sh;
                }
            }

            if (horizon.HasValue && (nearest == null || nearest.Value > horizon.Value)) continue;

            var totalValue = totalQty * p.UnitPrice;

            ws.Cell(row,  1).Value = p.Sku           ?? "";
            ws.Cell(row,  2).Value = p.Barcode;
            ws.Cell(row,  3).Value = p.Name;
            ws.Cell(row,  4).Value = p.Brand         ?? "";
            ws.Cell(row,  5).Value = p.Category      ?? "";
            ws.Cell(row,  6).Value = p.MaterialType  ?? "";
            ws.Cell(row,  7).Value = p.Specification ?? "";
            ws.Cell(row,  8).Value = p.Unit.ToString();
            ws.Cell(row,  9).Value = (double)totalQty;
            ws.Cell(row, 10).Value = nearest.HasValue ? nearest.Value.ToString("dd.MM.yyyy") : "";
            ws.Cell(row, 11).Value = location;
            ws.Cell(row, 12).Value = (double)p.UnitPrice;
            ws.Cell(row, 12).Style.NumberFormat.Format = "#,##0.00 ₺";
            ws.Cell(row, 13).Value = (double)totalValue;
            ws.Cell(row, 13).Style.NumberFormat.Format = "#,##0.00 ₺";

            if (totalQty <= p.MinStockLevel)
            {
                ws.Cell(row, 9).Style.Font.FontColor = XLColor.FromHtml("#D32F2F");
                ws.Cell(row, 9).Style.Font.Bold = true;
            }

            row++;
        }

        // Auto-size columns A-M
        for (int c = 1; c <= 13; c++) ws.Column(c).AdjustToContents();

        ws.SheetView.FreezeRows(1);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
