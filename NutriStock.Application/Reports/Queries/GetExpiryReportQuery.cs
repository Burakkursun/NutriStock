using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Reports.Queries
{
    // Faz 4F — Parti / SKT izlenebilirlik raporu (FEFO). GS1-128 ile toplanan
    // LotNumber'ı değerlendirir: hangi partiden ne kadar var, nerede, ne zaman
    // dolacak. Geri çağırma (recall) ve son-kullanma yönetimi için.
    public record GetExpiryReportQuery(int? WithinDays, string? Search)
        : IRequest<List<ExpiryRowDto>>;

    public class ExpiryRowDto
    {
        public string ProductName { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public string? LotNumber { get; set; }
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = string.Empty;
        public DateTime ExpirationDate { get; set; }
        public int DaysToExpiry { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public string ShelfCode { get; set; } = string.Empty;
    }

    public class GetExpiryReportQueryHandler
        : IRequestHandler<GetExpiryReportQuery, List<ExpiryRowDto>>
    {
        private readonly IApplicationDbContext _db;
        public GetExpiryReportQueryHandler(IApplicationDbContext db) => _db = db;

        public async Task<List<ExpiryRowDto>> Handle(GetExpiryReportQuery request, CancellationToken ct)
        {
            var q = from b in _db.StockBatches
                    where b.Quantity > 0
                    join p in _db.Products on b.ProductId equals p.Id
                    join s in _db.Shelves on b.ShelfId equals s.Id
                    join w in _db.Warehouses on s.WarehouseId equals w.Id
                    select new { b, p, s, w };

            if (request.WithinDays.HasValue)
            {
                var cutoff = DateTime.UtcNow.AddDays(request.WithinDays.Value);
                q = q.Where(x => x.b.ExpirationDate <= cutoff);
            }
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = request.Search.Trim();
                q = q.Where(x =>
                    x.p.Name.Contains(term) ||
                    x.p.Barcode.Contains(term) ||
                    (x.b.LotNumber != null && x.b.LotNumber.Contains(term)));
            }

            var rows = await q.OrderBy(x => x.b.ExpirationDate).Take(500).ToListAsync(ct);
            var now = DateTime.UtcNow;

            return rows.Select(x => new ExpiryRowDto
            {
                ProductName = x.p.Name,
                Barcode = x.p.Barcode,
                LotNumber = x.b.LotNumber,
                Quantity = x.b.Quantity,
                Unit = x.p.Unit.ToString(),
                ExpirationDate = x.b.ExpirationDate,
                DaysToExpiry = (int)Math.Floor((x.b.ExpirationDate - now).TotalDays),
                WarehouseName = x.w.Name,
                ShelfCode = x.s.ShelfCode
            }).ToList();
        }
    }
}
