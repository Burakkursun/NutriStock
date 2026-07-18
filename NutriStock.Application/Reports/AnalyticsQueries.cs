using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Reports;

// ─────────────────────────────────────────────────────────────────
// Faz 4A — İleri raporlar: ABC analizi, stok devir hızı, değerleme.
// Hepsi mevcut veriyle (Products+StockBatches+Transactions) çalışır.
// ─────────────────────────────────────────────────────────────────

// ═══ ABC ANALİZİ ═══
// Ürünleri envanter değerine (miktar × birim fiyat) göre sıralar ve
// kümülatif katkıya göre A (ilk %80) / B (%80-95) / C (son %5) sınıflar.
public class AbcRowDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? Category { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Value { get; set; }
    public decimal ValuePercent { get; set; }
    public decimal CumulativePercent { get; set; }
    public string Class { get; set; } = "C";
}
public class AbcReportDto
{
    public string Currency { get; set; } = "TRY";
    public decimal TotalValue { get; set; }
    public int CountA { get; set; }
    public int CountB { get; set; }
    public int CountC { get; set; }
    public decimal ValueA { get; set; }
    public decimal ValueB { get; set; }
    public decimal ValueC { get; set; }
    public List<AbcRowDto> Rows { get; set; } = new();
}

public record GetAbcAnalysisQuery : IRequest<AbcReportDto>;

public class GetAbcAnalysisQueryHandler : IRequestHandler<GetAbcAnalysisQuery, AbcReportDto>
{
    private readonly IApplicationDbContext _db;
    public GetAbcAnalysisQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<AbcReportDto> Handle(GetAbcAnalysisQuery req, CancellationToken ct)
    {
        var products = await _db.Products
            .AsNoTracking()
            .Select(p => new
            {
                p.Id, p.Name, p.Category, p.UnitPrice,
                Qty = p.StockBatches.Sum(b => (decimal?)b.Quantity) ?? 0m
            })
            .ToListAsync(ct);

        var rows = products
            .Select(p => new AbcRowDto
            {
                ProductId = p.Id, ProductName = p.Name, Category = p.Category,
                Quantity = p.Qty, UnitPrice = p.UnitPrice, Value = p.Qty * p.UnitPrice,
            })
            .Where(r => r.Value > 0)
            .OrderByDescending(r => r.Value)
            .ToList();

        var total = rows.Sum(r => r.Value);
        var report = new AbcReportDto { TotalValue = total };
        if (total <= 0) { report.Rows = rows; return report; }

        decimal cum = 0;
        foreach (var r in rows)
        {
            // Sınıf, bu ürün EKLENMEDEN ÖNCEKİ kümülatife göre belirlenir:
            // böylece 80/95 eşiğini AŞAN ürün üst (daha önemli) sınıfta kalır —
            // tek bir pahalı ürün bile %80'i geçse "A" olur.
            var prevCumPercent = cum / total * 100m;
            r.Class = prevCumPercent < 80m ? "A" : (prevCumPercent < 95m ? "B" : "C");

            r.ValuePercent = Math.Round(r.Value / total * 100, 2);
            cum += r.Value;
            r.CumulativePercent = Math.Round(cum / total * 100, 2);
        }

        report.Rows = rows;
        report.CountA = rows.Count(r => r.Class == "A");
        report.CountB = rows.Count(r => r.Class == "B");
        report.CountC = rows.Count(r => r.Class == "C");
        report.ValueA = rows.Where(r => r.Class == "A").Sum(r => r.Value);
        report.ValueB = rows.Where(r => r.Class == "B").Sum(r => r.Value);
        report.ValueC = rows.Where(r => r.Class == "C").Sum(r => r.Value);
        return report;
    }
}

// ═══ STOK DEVİR HIZI ═══
// Dönem tüketim değeri / mevcut envanter değeri ≈ devir oranı.
// (Ortalama envanter anlık görüntüsüyle yaklaşıklanır — snapshot yok.)
public class TurnoverRowDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? Unit { get; set; }
    public decimal ConsumedQuantity { get; set; }
    public decimal ConsumedValue { get; set; }
    public decimal CurrentStock { get; set; }
    public decimal TurnoverRatio { get; set; }   // tüketim / mevcut
}
public class TurnoverReportDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public string Currency { get; set; } = "TRY";
    public decimal TotalConsumptionValue { get; set; }
    public decimal CurrentInventoryValue { get; set; }
    public decimal OverallTurnover { get; set; }
    public int DaysOnHand { get; set; }           // dönemi ürüne bölerek tahmin
    public List<TurnoverRowDto> TopMovers { get; set; } = new();
    public List<TurnoverRowDto> SlowMovers { get; set; } = new();
}

public record GetTurnoverReportQuery(DateTime? From, DateTime? To) : IRequest<TurnoverReportDto>;

public class GetTurnoverReportQueryHandler : IRequestHandler<GetTurnoverReportQuery, TurnoverReportDto>
{
    private readonly IApplicationDbContext _db;
    public GetTurnoverReportQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<TurnoverReportDto> Handle(GetTurnoverReportQuery req, CancellationToken ct)
    {
        var to = req.To ?? DateTime.UtcNow;
        var from = req.From ?? to.AddDays(-30);
        var days = Math.Max(1, (int)(to - from).TotalDays);

        // Dönemdeki OUT hareketleri (tüketim) — Transfer hariç.
        var outs = await _db.Transactions
            .AsNoTracking()
            .Where(t => t.TransactionType == TransactionType.OUT
                     && t.Reason != TransactionReason.Transfer
                     && t.TransactionDate >= from && t.TransactionDate < to)
            .Select(t => new { t.ProductId, t.Quantity, t.UnitPriceAtTransaction, ProductName = t.Product.Name, Unit = t.Product.Unit })
            .ToListAsync(ct);

        // Ürün başına mevcut stok + değer.
        var stock = await _db.Products
            .AsNoTracking()
            .Select(p => new { p.Id, p.Name, p.UnitPrice, Qty = p.StockBatches.Sum(b => (decimal?)b.Quantity) ?? 0m })
            .ToListAsync(ct);
        var stockMap = stock.ToDictionary(s => s.Id, s => s);

        var byProduct = outs
            .GroupBy(o => o.ProductId)
            .Select(g =>
            {
                stockMap.TryGetValue(g.Key, out var s);
                var current = s?.Qty ?? 0m;
                var consumedValue = g.Sum(x => x.Quantity * x.UnitPriceAtTransaction);
                var consumedQty = g.Sum(x => x.Quantity);
                return new TurnoverRowDto
                {
                    ProductId = g.Key,
                    ProductName = g.First().ProductName,
                    Unit = g.First().Unit.ToString(),
                    ConsumedQuantity = consumedQty,
                    ConsumedValue = consumedValue,
                    CurrentStock = current,
                    TurnoverRatio = current > 0 ? Math.Round(consumedQty / current, 2) : 0m,
                };
            })
            .ToList();

        var totalConsumption = byProduct.Sum(x => x.ConsumedValue);
        var currentInvValue = stock.Sum(s => s.Qty * s.UnitPrice);
        var overall = currentInvValue > 0 ? Math.Round(totalConsumption / currentInvValue, 2) : 0m;
        // Günlük tüketim hızı → kaç günlük stok var (basit tahmin).
        var dailyConsumption = totalConsumption / days;
        var daysOnHand = dailyConsumption > 0 ? (int)Math.Round(currentInvValue / dailyConsumption) : 0;

        return new TurnoverReportDto
        {
            From = from, To = to,
            TotalConsumptionValue = totalConsumption,
            CurrentInventoryValue = currentInvValue,
            OverallTurnover = overall,
            DaysOnHand = daysOnHand,
            TopMovers = byProduct.OrderByDescending(x => x.ConsumedValue).Take(15).ToList(),
            SlowMovers = byProduct.Where(x => x.CurrentStock > 0).OrderBy(x => x.ConsumedQuantity).Take(15).ToList(),
        };
    }
}

// ═══ DEĞERLEME ═══
// Mevcut envanter değeri; kategori ve depo kırılımı.
public class ValuationBreakdownDto
{
    public string Label { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public decimal Quantity { get; set; }
    public decimal Value { get; set; }
    public decimal Percent { get; set; }
}
public class ValuationReportDto
{
    public string Currency { get; set; } = "TRY";
    public decimal TotalValue { get; set; }
    public int ProductCount { get; set; }
    public List<ValuationBreakdownDto> ByCategory { get; set; } = new();
    public List<ValuationBreakdownDto> ByWarehouse { get; set; } = new();
}

public record GetValuationReportQuery : IRequest<ValuationReportDto>;

public class GetValuationReportQueryHandler : IRequestHandler<GetValuationReportQuery, ValuationReportDto>
{
    private readonly IApplicationDbContext _db;
    public GetValuationReportQueryHandler(IApplicationDbContext db) { _db = db; }

    public async Task<ValuationReportDto> Handle(GetValuationReportQuery req, CancellationToken ct)
    {
        // Kategori kırılımı — ürün değeri = miktar × birim fiyat.
        var products = await _db.Products
            .AsNoTracking()
            .Select(p => new { p.Category, p.UnitPrice, Qty = p.StockBatches.Sum(b => (decimal?)b.Quantity) ?? 0m })
            .ToListAsync(ct);

        var withValue = products.Select(p => new { Cat = string.IsNullOrWhiteSpace(p.Category) ? "(Kategorisiz)" : p.Category!, p.Qty, Value = p.Qty * p.UnitPrice }).ToList();
        var total = withValue.Sum(p => p.Value);

        var byCat = withValue
            .GroupBy(p => p.Cat)
            .Select(g => new ValuationBreakdownDto
            {
                Label = g.Key, ProductCount = g.Count(), Quantity = g.Sum(x => x.Qty), Value = g.Sum(x => x.Value),
                Percent = total > 0 ? Math.Round(g.Sum(x => x.Value) / total * 100, 1) : 0m,
            })
            .OrderByDescending(x => x.Value).ToList();

        // Depo kırılımı — parti bazında (batch.Quantity × product.UnitPrice).
        var byWh = await _db.StockBatches
            .AsNoTracking()
            .Where(b => b.Quantity > 0)
            .GroupBy(b => b.Shelf.Warehouse.Name)
            .Select(g => new ValuationBreakdownDto
            {
                Label = g.Key,
                ProductCount = g.Select(x => x.ProductId).Distinct().Count(),
                Quantity = g.Sum(x => x.Quantity),
                Value = g.Sum(x => x.Quantity * x.Product.UnitPrice),
            })
            .ToListAsync(ct);
        foreach (var w in byWh) w.Percent = total > 0 ? Math.Round(w.Value / total * 100, 1) : 0m;

        return new ValuationReportDto
        {
            TotalValue = total,
            ProductCount = withValue.Count(p => p.Value > 0),
            ByCategory = byCat,
            ByWarehouse = byWh.OrderByDescending(x => x.Value).ToList(),
        };
    }
}
