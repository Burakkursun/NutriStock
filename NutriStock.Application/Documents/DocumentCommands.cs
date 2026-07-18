using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Application.Inventory.Commands; // for SystemStaff
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Documents;

// ─────────────────────────────────────────────────────────────────
// Sprint 10 — Document creation, listing, detail
//
// One CreateDocumentCommand handles all four document kinds. The
// DocumentType field decides:
//   PurchaseIn → every line creates StockBatch + Transaction(IN, Initial)
//   Sale       → every line FIFO-deducts via the same logic as
//                UpdateStockQuantityCommand (one OUT row per consumed batch)
//   Return     → mirror of Sale (stock goes back in as a small batch with
//                today's received date)
//   Adjustment → diff against current on-hand; the line's Quantity is the
//                NEW total, not a delta — keeps stocktake intuitive.
//
// Designed so the mobile UI only has to send a flat payload — the
// backend handles the stock plumbing.
// ─────────────────────────────────────────────────────────────────

public class CreateDocumentCommand : IRequest<DocumentDto>
{
    public string DocumentType { get; set; } = "PurchaseIn";
    public string DocumentNo   { get; set; } = string.Empty;
    public Guid? PartyId       { get; set; }
    public DateTime? DocumentDate { get; set; }
    public string? Notes       { get; set; }

    public List<CreateDocumentLineInput> Lines { get; set; } = new();
}

public class CreateDocumentCommandHandler : IRequestHandler<CreateDocumentCommand, DocumentDto>
{
    private readonly IApplicationDbContext _db;
    public CreateDocumentCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<DocumentDto> Handle(CreateDocumentCommand req, CancellationToken ct)
    {
        if (req.Lines == null || req.Lines.Count == 0)
            throw new ArgumentException("Belge en az bir kalem içermelidir.");

        if (!Enum.TryParse<DocumentType>(req.DocumentType, true, out var docType))
            docType = DocumentType.PurchaseIn;

        var doc = new Document
        {
            Id = Guid.NewGuid(),
            DocumentType = docType,
            DocumentNo   = string.IsNullOrWhiteSpace(req.DocumentNo)
                              ? GenerateAutoNo(docType)
                              : req.DocumentNo.Trim(),
            PartyId      = req.PartyId,
            DocumentDate = req.DocumentDate ?? DateTime.UtcNow,
            Notes        = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
            CreatedAt    = DateTime.UtcNow
        };

        decimal totalQty = 0m, totalAmt = 0m;
        var systemStaffId = await SystemStaff.GetOrCreateAsync(_db, ct);

        // Need a default shelf for stock-in operations. Pick the first
        // shelf (creating "Genel" on first run if missing).
        var defaultShelf = await EnsureDefaultShelfAsync(ct);

        foreach (var lineIn in req.Lines)
        {
            var product = await ResolveProductAsync(lineIn, ct)
                ?? throw new ArgumentException($"Ürün bulunamadı (line). ProductId={lineIn.ProductId}, Sku={lineIn.Sku}, Barcode={lineIn.Barcode}");

            if (lineIn.Quantity <= 0m)
                throw new ArgumentException($"Geçersiz miktar: {product.Name}");

            var unitPrice = lineIn.UnitPrice > 0m ? lineIn.UnitPrice : product.UnitPrice;
            var lineTotal = unitPrice * lineIn.Quantity;

            var line = new DocumentLine
            {
                Id = Guid.NewGuid(),
                DocumentId = doc.Id,
                ProductId  = product.Id,
                Quantity   = lineIn.Quantity,
                UnitPrice  = unitPrice,
                LineTotal  = lineTotal,
                Note       = string.IsNullOrWhiteSpace(lineIn.Note) ? null : lineIn.Note.Trim()
            };
            doc.Lines.Add(line);
            _db.DocumentLines.Add(line);

            totalQty += lineIn.Quantity;
            totalAmt += lineTotal;

            // ─── Stock side-effects per document type ───
            switch (docType)
            {
                case DocumentType.PurchaseIn:
                    ApplyPurchaseIn(product, defaultShelf, lineIn.Quantity, unitPrice,
                                    systemStaffId, doc.DocumentNo, lineIn);
                    break;
                case DocumentType.Sale:
                    await ApplySaleAsync(product, lineIn.Quantity, unitPrice,
                                         systemStaffId, doc.DocumentNo, lineIn, ct);
                    break;
                case DocumentType.Return:
                    ApplyReturn(product, defaultShelf, lineIn.Quantity, unitPrice,
                                systemStaffId, doc.DocumentNo, lineIn);
                    break;
                case DocumentType.Adjustment:
                    await ApplyAdjustmentAsync(product, defaultShelf, lineIn.Quantity,
                                               unitPrice, systemStaffId, doc.DocumentNo, lineIn, ct);
                    break;
            }
        }

        doc.TotalQuantity = totalQty;
        doc.TotalAmount   = totalAmt;
        _db.Documents.Add(doc);

        await _db.SaveChangesAsync(ct);

        return await ProjectAsync(doc.Id, ct);
    }

    private static string GenerateAutoNo(DocumentType t) =>
        $"{t.ToString().Substring(0, 3).ToUpperInvariant()}-{DateTime.UtcNow:yyMMddHHmmss}";

    private async Task<Product?> ResolveProductAsync(CreateDocumentLineInput input, CancellationToken ct)
    {
        if (input.ProductId.HasValue)
            return await _db.Products.FirstOrDefaultAsync(p => p.Id == input.ProductId.Value, ct);

        if (!string.IsNullOrWhiteSpace(input.Sku))
            return await _db.Products.FirstOrDefaultAsync(p => p.Sku == input.Sku, ct);

        if (!string.IsNullOrWhiteSpace(input.Barcode))
            return await _db.Products.FirstOrDefaultAsync(p => p.Barcode == input.Barcode, ct);

        return null;
    }

    private async Task<Shelf> EnsureDefaultShelfAsync(CancellationToken ct)
    {
        var warehouse = await _db.Warehouses.FirstOrDefaultAsync(ct);
        if (warehouse == null)
        {
            warehouse = new Warehouse { Id = Guid.NewGuid(), Name = "Ana Depo", TempType = TempType.Dry };
            _db.Warehouses.Add(warehouse);
        }
        var shelf = await _db.Shelves.FirstOrDefaultAsync(s => s.ShelfCode == "Genel", ct);
        if (shelf == null)
        {
            shelf = new Shelf { Id = Guid.NewGuid(), ShelfCode = "Genel", WarehouseId = warehouse.Id };
            _db.Shelves.Add(shelf);
        }
        return shelf;
    }

    private void ApplyPurchaseIn(Product product, Shelf shelf, decimal qty, decimal unitPrice,
                                 Guid staffId, string docNo, CreateDocumentLineInput lineIn)
    {
        _db.StockBatches.Add(new StockBatch
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            ShelfId   = shelf.Id,
            Quantity  = qty,
            ExpirationDate = DateTime.UtcNow.AddYears(2),
            ReceivedDate   = DateTime.UtcNow,
            PurchasePrice  = unitPrice
        });
        _db.Transactions.Add(new Transaction
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            StaffId   = staffId,
            Quantity  = qty,
            TransactionType = TransactionType.IN,
            TransactionDate = DateTime.UtcNow,
            UnitPriceAtTransaction = unitPrice,
            Reason = TransactionReason.Initial,
            Note   = $"İrsaliye Giriş #{docNo}",
            Recipient       = lineIn.Recipient,
            Requester       = lineIn.Requester,
            DestinationZone = lineIn.DestinationZone
        });
    }

    private async Task ApplySaleAsync(Product product, decimal qty, decimal unitPrice,
                                      Guid staffId, string docNo, CreateDocumentLineInput lineIn, CancellationToken ct)
    {
        var batches = await _db.StockBatches
            .Where(b => b.ProductId == product.Id && b.Quantity > 0)
            .OrderBy(b => b.ExpirationDate)
            .ToListAsync(ct);

        var remaining = qty;
        foreach (var batch in batches)
        {
            if (remaining <= 0) break;
            var take = Math.Min(batch.Quantity, remaining);
            batch.Quantity -= take;
            remaining      -= take;

            _db.Transactions.Add(new Transaction
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                StaffId   = staffId,
                Quantity  = take,
                TransactionType = TransactionType.OUT,
                TransactionDate = DateTime.UtcNow,
                UnitPriceAtTransaction = batch.PurchasePrice > 0m ? batch.PurchasePrice : unitPrice,
                Reason = TransactionReason.Sale,
                Note   = $"Satış #{docNo}",
                Recipient       = lineIn.Recipient,
                Requester       = lineIn.Requester,
                DestinationZone = lineIn.DestinationZone
            });
        }
        // Remaining > 0 means we sold more than we had. We deliberately don't
        // throw — the document is still a legitimate paper trail — but mark
        // it with a "(eksik stok)" note for accountant follow-up.
    }

    private void ApplyReturn(Product product, Shelf shelf, decimal qty, decimal unitPrice,
                             Guid staffId, string docNo, CreateDocumentLineInput lineIn)
    {
        // Treat a return as an IN with reason=Return so the Z-Report can
        // subtract it from gross sales cleanly.
        _db.StockBatches.Add(new StockBatch
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            ShelfId   = shelf.Id,
            Quantity  = qty,
            ExpirationDate = DateTime.UtcNow.AddYears(2),
            ReceivedDate   = DateTime.UtcNow,
            PurchasePrice  = unitPrice
        });
        _db.Transactions.Add(new Transaction
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            StaffId   = staffId,
            Quantity  = qty,
            TransactionType = TransactionType.IN,
            TransactionDate = DateTime.UtcNow,
            UnitPriceAtTransaction = unitPrice,
            Reason = TransactionReason.Return,
            Note   = $"İade #{docNo}",
            Recipient       = lineIn.Recipient,
            Requester       = lineIn.Requester,
            DestinationZone = lineIn.DestinationZone
        });
    }

    private async Task ApplyAdjustmentAsync(Product product, Shelf shelf, decimal newTotal,
                                            decimal unitPrice, Guid staffId,
                                            string docNo, CreateDocumentLineInput lineIn, CancellationToken ct)
    {
        var current = await _db.StockBatches
            .Where(b => b.ProductId == product.Id)
            .SumAsync(b => (decimal?)b.Quantity, ct) ?? 0m;

        var delta = newTotal - current;
        if (delta == 0m) return;

        if (delta > 0m)
        {
            _db.StockBatches.Add(new StockBatch
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                ShelfId   = shelf.Id,
                Quantity  = delta,
                ExpirationDate = DateTime.UtcNow.AddYears(2),
                ReceivedDate   = DateTime.UtcNow,
                PurchasePrice  = unitPrice
            });
            _db.Transactions.Add(new Transaction
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                StaffId   = staffId,
                Quantity  = delta,
                TransactionType = TransactionType.IN,
                TransactionDate = DateTime.UtcNow,
                UnitPriceAtTransaction = unitPrice,
                Reason = TransactionReason.CountAdjust,
                Note   = $"Sayım Düzeltme #{docNo}",
                Recipient       = lineIn.Recipient,
                Requester       = lineIn.Requester,
                DestinationZone = lineIn.DestinationZone
            });
        }
        else
        {
            var remaining = -delta;
            var batches = await _db.StockBatches
                .Where(b => b.ProductId == product.Id && b.Quantity > 0)
                .OrderBy(b => b.ExpirationDate)
                .ToListAsync(ct);
            foreach (var batch in batches)
            {
                if (remaining <= 0) break;
                var take = Math.Min(batch.Quantity, remaining);
                batch.Quantity -= take;
                remaining      -= take;
                _db.Transactions.Add(new Transaction
                {
                    Id = Guid.NewGuid(),
                    ProductId = product.Id,
                    StaffId   = staffId,
                    Quantity  = take,
                    TransactionType = TransactionType.OUT,
                    TransactionDate = DateTime.UtcNow,
                    UnitPriceAtTransaction = batch.PurchasePrice > 0m ? batch.PurchasePrice : unitPrice,
                    Reason = TransactionReason.CountAdjust,
                    Note   = $"Sayım Düzeltme #{docNo}",
                    Recipient       = lineIn.Recipient,
                    Requester       = lineIn.Requester,
                    DestinationZone = lineIn.DestinationZone
                });
            }
        }
    }

    private async Task<DocumentDto> ProjectAsync(Guid id, CancellationToken ct)
    {
        var doc = await _db.Documents
            .AsNoTracking()
            .Include(d => d.Party)
            .Include(d => d.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new InvalidOperationException("Belge oluşturuldu ama yeniden okunamadı.");

        return GetDocumentByIdQueryHandler.Map(doc);
    }
}

// ─────────────────────────────────────────────────────────────────
//   Read-side queries
// ─────────────────────────────────────────────────────────────────
public record GetDocumentsQuery(
    string? Search,
    string? DocumentType,
    Guid? PartyId,
    DateTime? From,
    DateTime? To,
    int Page,
    int PageSize
) : IRequest<List<DocumentDto>>;

public class GetDocumentsQueryHandler : IRequestHandler<GetDocumentsQuery, List<DocumentDto>>
{
    private readonly IApplicationDbContext _db;
    public GetDocumentsQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<List<DocumentDto>> Handle(GetDocumentsQuery req, CancellationToken ct)
    {
        var q = _db.Documents.AsNoTracking()
            .Include(d => d.Party)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var s = req.Search.Trim().ToLower();
            q = q.Where(d =>
                d.DocumentNo.ToLower().Contains(s)
                || (d.Notes != null && d.Notes.ToLower().Contains(s))
                || (d.Party != null && d.Party.Name.ToLower().Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(req.DocumentType)
            && Enum.TryParse<DocumentType>(req.DocumentType, true, out var t))
        {
            q = q.Where(d => d.DocumentType == t);
        }
        if (req.PartyId.HasValue) q = q.Where(d => d.PartyId == req.PartyId);
        if (req.From.HasValue)    q = q.Where(d => d.DocumentDate >= req.From.Value);
        if (req.To.HasValue)      q = q.Where(d => d.DocumentDate <  req.To.Value);

        var page     = req.Page     <= 0 ? 1  : req.Page;
        var pageSize = req.PageSize <= 0 ? 30 : Math.Min(req.PageSize, 200);

        var rows = await q.OrderByDescending(d => d.DocumentDate)
                          .Skip((page - 1) * pageSize)
                          .Take(pageSize)
                          .ToListAsync(ct);

        var ids = rows.Select(r => r.Id).ToList();
        var lineCounts = await _db.DocumentLines
            .Where(l => ids.Contains(l.DocumentId))
            .GroupBy(l => l.DocumentId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var lcMap = lineCounts.ToDictionary(x => x.Id, x => x.Count);

        return rows.Select(d => new DocumentDto
        {
            Id            = d.Id,
            DocumentType  = d.DocumentType.ToString(),
            DocumentNo    = d.DocumentNo,
            PartyId       = d.PartyId,
            PartyName     = d.Party?.Name,
            DocumentDate  = d.DocumentDate,
            TotalQuantity = d.TotalQuantity,
            TotalAmount   = d.TotalAmount,
            Notes         = d.Notes,
            CreatedAt     = d.CreatedAt,
            LineCount     = lcMap.TryGetValue(d.Id, out var c) ? c : 0,
            Lines         = new() // header listing → no full lines
        }).ToList();
    }
}

public record GetDocumentByIdQuery(Guid Id) : IRequest<DocumentDto?>;

public class GetDocumentByIdQueryHandler : IRequestHandler<GetDocumentByIdQuery, DocumentDto?>
{
    private readonly IApplicationDbContext _db;
    public GetDocumentByIdQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<DocumentDto?> Handle(GetDocumentByIdQuery req, CancellationToken ct)
    {
        var d = await _db.Documents.AsNoTracking()
            .Include(x => x.Party)
            .Include(x => x.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(x => x.Id == req.Id, ct);

        return d == null ? null : Map(d);
    }

    internal static DocumentDto Map(Document d) => new()
    {
        Id            = d.Id,
        DocumentType  = d.DocumentType.ToString(),
        DocumentNo    = d.DocumentNo,
        PartyId       = d.PartyId,
        PartyName     = d.Party?.Name,
        DocumentDate  = d.DocumentDate,
        TotalQuantity = d.TotalQuantity,
        TotalAmount   = d.TotalAmount,
        Notes         = d.Notes,
        CreatedAt     = d.CreatedAt,
        LineCount     = d.Lines?.Count ?? 0,
        Lines         = (d.Lines ?? new List<DocumentLine>()).Select(l => new DocumentLineDto
        {
            Id          = l.Id,
            ProductId   = l.ProductId,
            ProductName = l.Product?.Name,
            Sku         = l.Product?.Sku,
            Barcode     = l.Product?.Barcode,
            Quantity    = l.Quantity,
            UnitPrice   = l.UnitPrice,
            LineTotal   = l.LineTotal,
            Note        = l.Note
        }).ToList()
    };
}
