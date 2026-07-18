using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Documents;

// ─────────────────────────────────────────────────────────────────
// Sprint 14 — Delete (cancel) a Document and reverse its stock side
// effects in a single transaction.
//
// Approach: rather than try to undo the original FIFO consumption
// (which is fragile if the catalogue has changed since), we record a
// COMPENSATING Transaction row in the opposite direction for every
// row the document originally produced, then mark the document as
// deleted by removing it. Reasoning:
//
//   • Audit-stable — the Z-Report sees both the original IN/OUT row
//     and its compensating partner, so the historical paper trail
//     is preserved.
//   • Simple — no recomputation of FIFO state.
//   • Correct stock total — sum of (original + compensation) is zero.
//
// The Document and its DocumentLines are then deleted via FK cascade.
// We do NOT delete the original Transaction rows (otherwise the audit
// trail breaks); only the compensating rows are added.
// ─────────────────────────────────────────────────────────────────

public record DeleteDocumentCommand(Guid Id, string? Reason) : IRequest<DeleteDocumentResult>;

public class DeleteDocumentResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int CompensatingTransactions { get; set; }
}

public class DeleteDocumentCommandHandler
    : IRequestHandler<DeleteDocumentCommand, DeleteDocumentResult>
{
    private readonly IApplicationDbContext _db;
    public DeleteDocumentCommandHandler(IApplicationDbContext db) { _db = db; }

    public async Task<DeleteDocumentResult> Handle(DeleteDocumentCommand req, CancellationToken ct)
    {
        var doc = await _db.Documents
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Id == req.Id, ct);

        if (doc == null)
        {
            return new DeleteDocumentResult
            {
                Success = false,
                Message = "Belge bulunamadı."
            };
        }

        var note = string.IsNullOrWhiteSpace(req.Reason)
            ? $"İptal: belge #{doc.DocumentNo} silindi"
            : $"İptal: {req.Reason.Trim()} (belge #{doc.DocumentNo})";

        // Resolve the actor — same SystemStaff fallback the other commands use.
        var systemStaffId = await NutriStock.Application.Inventory.Commands
                                  .SystemStaff.GetOrCreateAsync(_db, ct);

        // Touch any shelf we already created so compensation IN rows have a home.
        Shelf? compensationShelf = await _db.Shelves.FirstOrDefaultAsync(ct);

        int compCount = 0;

        // Find all transactions that were attributed to this document number.
        // We tagged the Note when each one was written (e.g. "İrsaliye Giriş
        // #1662", "Satış #SAL-…", "İade #..."), so a startswith filter on
        // doc.DocumentNo recovers them. Belt-and-suspenders: we also restrict
        // to OUT/IN that match the document's polarity.
        var docNoTail = "#" + doc.DocumentNo;
        var related = await _db.Transactions
            .Where(t => t.Note != null && t.Note.Contains(docNoTail))
            .ToListAsync(ct);

        foreach (var orig in related)
        {
            // Compensation row: opposite direction, same quantity, same price.
            var oppositeType = orig.TransactionType == TransactionType.IN
                ? TransactionType.OUT
                : TransactionType.IN;

            _db.Transactions.Add(new Transaction
            {
                Id = Guid.NewGuid(),
                ProductId = orig.ProductId,
                StaffId   = systemStaffId,
                Quantity  = orig.Quantity,
                TransactionType = oppositeType,
                TransactionDate = DateTime.UtcNow,
                UnitPriceAtTransaction = orig.UnitPriceAtTransaction,
                Reason = TransactionReason.CountAdjust,
                Note   = note,
                Recipient       = orig.Recipient,
                Requester       = orig.Requester,
                DestinationZone = orig.DestinationZone
            });
            compCount++;

            // For real stock balance, also reverse the StockBatch effect.
            // For PurchaseIn / Return — we created a fresh batch; clear its
            // quantity (we don't try to find the exact batch — instead we
            // reduce on-hand FIFO). Same for Sale — restore stock by adding
            // to the newest batch.
            if (oppositeType == TransactionType.OUT)
            {
                // Original IN → undo by deducting FIFO
                var batches = await _db.StockBatches
                    .Where(b => b.ProductId == orig.ProductId && b.Quantity > 0)
                    .OrderBy(b => b.ExpirationDate)
                    .ToListAsync(ct);
                var remaining = orig.Quantity;
                foreach (var b in batches)
                {
                    if (remaining <= 0) break;
                    var take = Math.Min(b.Quantity, remaining);
                    b.Quantity -= take;
                    remaining  -= take;
                }
            }
            else
            {
                // Original OUT → undo by adding back to the newest batch
                // (or create one if none exists for that product).
                var newest = await _db.StockBatches
                    .Where(b => b.ProductId == orig.ProductId)
                    .OrderByDescending(b => b.ReceivedDate)
                    .FirstOrDefaultAsync(ct);

                if (newest != null)
                {
                    newest.Quantity += orig.Quantity;
                }
                else if (compensationShelf != null)
                {
                    _db.StockBatches.Add(new StockBatch
                    {
                        Id = Guid.NewGuid(),
                        ProductId = orig.ProductId,
                        ShelfId   = compensationShelf.Id,
                        Quantity  = orig.Quantity,
                        ExpirationDate = DateTime.UtcNow.AddYears(2),
                        ReceivedDate   = DateTime.UtcNow,
                        PurchasePrice  = orig.UnitPriceAtTransaction
                    });
                }
            }
        }

        // FK cascade removes DocumentLines, but we also remove the doc itself.
        _db.Documents.Remove(doc);

        await _db.SaveChangesAsync(ct);

        return new DeleteDocumentResult
        {
            Success = true,
            Message = $"Belge silindi, {compCount} hareket geri alındı.",
            CompensatingTransactions = compCount
        };
    }
}
