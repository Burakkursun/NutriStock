using ClosedXML.Excel;
using MediatR;

namespace NutriStock.Application.Reports;

// ─────────────────────────────────────────────────────────────────
// Faz 4A — Analitik raporları tek Excel çalışma kitabı olarak dışa aktarır
// (ABC / Devir Hızı / Değerleme sekmeleri). Yönetici tek dosyayı indirir.
// ─────────────────────────────────────────────────────────────────
public record ExportAnalyticsQuery(DateTime? From, DateTime? To) : IRequest<byte[]>;

public class ExportAnalyticsQueryHandler : IRequestHandler<ExportAnalyticsQuery, byte[]>
{
    private readonly IMediator _mediator;
    public ExportAnalyticsQueryHandler(IMediator mediator) { _mediator = mediator; }

    public async Task<byte[]> Handle(ExportAnalyticsQuery req, CancellationToken ct)
    {
        var abc = await _mediator.Send(new GetAbcAnalysisQuery(), ct);
        var turnover = await _mediator.Send(new GetTurnoverReportQuery(req.From, req.To), ct);
        var valuation = await _mediator.Send(new GetValuationReportQuery(), ct);

        using var wb = new XLWorkbook();

        // ── ABC sekmesi ──
        var s1 = wb.Worksheets.Add("ABC Analizi");
        s1.Cell(1, 1).Value = "Ürün";
        s1.Cell(1, 2).Value = "Kategori";
        s1.Cell(1, 3).Value = "Miktar";
        s1.Cell(1, 4).Value = "Birim Fiyat";
        s1.Cell(1, 5).Value = "Değer";
        s1.Cell(1, 6).Value = "Değer %";
        s1.Cell(1, 7).Value = "Kümülatif %";
        s1.Cell(1, 8).Value = "Sınıf";
        s1.Row(1).Style.Font.Bold = true;
        var r = 2;
        foreach (var row in abc.Rows)
        {
            s1.Cell(r, 1).Value = row.ProductName;
            s1.Cell(r, 2).Value = row.Category ?? "";
            s1.Cell(r, 3).Value = row.Quantity;
            s1.Cell(r, 4).Value = row.UnitPrice;
            s1.Cell(r, 5).Value = row.Value;
            s1.Cell(r, 6).Value = row.ValuePercent;
            s1.Cell(r, 7).Value = row.CumulativePercent;
            s1.Cell(r, 8).Value = row.Class;
            r++;
        }
        s1.Columns().AdjustToContents();

        // ── Devir Hızı sekmesi (top hareket edenler) ──
        var s2 = wb.Worksheets.Add("Devir Hizi");
        s2.Cell(1, 1).Value = "Dönem";
        s2.Cell(1, 2).Value = turnover.From.ToString("yyyy-MM-dd") + " → " + turnover.To.ToString("yyyy-MM-dd");
        s2.Cell(2, 1).Value = "Toplam Tüketim Değeri";
        s2.Cell(2, 2).Value = turnover.TotalConsumptionValue;
        s2.Cell(3, 1).Value = "Mevcut Envanter Değeri";
        s2.Cell(3, 2).Value = turnover.CurrentInventoryValue;
        s2.Cell(4, 1).Value = "Genel Devir Oranı";
        s2.Cell(4, 2).Value = turnover.OverallTurnover;
        s2.Cell(5, 1).Value = "Tahmini Stok Gün Sayısı";
        s2.Cell(5, 2).Value = turnover.DaysOnHand;
        s2.Cell(7, 1).Value = "En Çok Hareket Edenler";
        s2.Cell(7, 1).Style.Font.Bold = true;
        s2.Cell(8, 1).Value = "Ürün";
        s2.Cell(8, 2).Value = "Tüketilen Miktar";
        s2.Cell(8, 3).Value = "Tüketilen Değer";
        s2.Cell(8, 4).Value = "Mevcut Stok";
        s2.Row(8).Style.Font.Bold = true;
        r = 9;
        foreach (var row in turnover.TopMovers)
        {
            s2.Cell(r, 1).Value = row.ProductName;
            s2.Cell(r, 2).Value = row.ConsumedQuantity;
            s2.Cell(r, 3).Value = row.ConsumedValue;
            s2.Cell(r, 4).Value = row.CurrentStock;
            r++;
        }
        s2.Columns().AdjustToContents();

        // ── Değerleme sekmesi ──
        var s3 = wb.Worksheets.Add("Degerleme");
        s3.Cell(1, 1).Value = "Toplam Envanter Değeri";
        s3.Cell(1, 2).Value = valuation.TotalValue;
        s3.Cell(3, 1).Value = "Kategori Kırılımı";
        s3.Cell(3, 1).Style.Font.Bold = true;
        s3.Cell(4, 1).Value = "Kategori";
        s3.Cell(4, 2).Value = "Ürün Sayısı";
        s3.Cell(4, 3).Value = "Değer";
        s3.Cell(4, 4).Value = "Pay %";
        s3.Row(4).Style.Font.Bold = true;
        r = 5;
        foreach (var b in valuation.ByCategory)
        {
            s3.Cell(r, 1).Value = b.Label;
            s3.Cell(r, 2).Value = b.ProductCount;
            s3.Cell(r, 3).Value = b.Value;
            s3.Cell(r, 4).Value = b.Percent;
            r++;
        }
        r += 1;
        s3.Cell(r, 1).Value = "Depo Kırılımı";
        s3.Cell(r, 1).Style.Font.Bold = true;
        r++;
        s3.Cell(r, 1).Value = "Depo";
        s3.Cell(r, 2).Value = "Ürün Sayısı";
        s3.Cell(r, 3).Value = "Değer";
        s3.Cell(r, 4).Value = "Pay %";
        s3.Row(r).Style.Font.Bold = true;
        r++;
        foreach (var b in valuation.ByWarehouse)
        {
            s3.Cell(r, 1).Value = b.Label;
            s3.Cell(r, 2).Value = b.ProductCount;
            s3.Cell(r, 3).Value = b.Value;
            s3.Cell(r, 4).Value = b.Percent;
            r++;
        }
        s3.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
