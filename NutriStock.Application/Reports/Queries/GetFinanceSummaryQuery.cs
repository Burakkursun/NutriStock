using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Enums;

namespace NutriStock.Application.Reports.Queries
{
    // Faz 4G — Finans/Muhasebe özeti. Nakit akışı (tahsilat/tediye) burada
    // kesin olarak toplanır; toplam alacak/borç (AR/AP) mevcut cari bakiye
    // ucundan (GetPartyBalancesQuery) istemci tarafında toplanır — böylece
    // tek doğruluk kaynağı korunur.
    public record GetFinanceSummaryQuery : IRequest<FinanceSummaryDto>;

    public class FinanceSummaryDto
    {
        public decimal CashInMonth { get; set; }   // bu ay tahsilat (Incoming)
        public decimal CashOutMonth { get; set; }  // bu ay tediye (Outgoing)
        public decimal NetMonth { get; set; }
        public decimal CashInTotal { get; set; }
        public decimal CashOutTotal { get; set; }
        public int PaymentCountMonth { get; set; }
    }

    public class GetFinanceSummaryQueryHandler
        : IRequestHandler<GetFinanceSummaryQuery, FinanceSummaryDto>
    {
        private readonly IApplicationDbContext _db;
        public GetFinanceSummaryQueryHandler(IApplicationDbContext db) => _db = db;

        public async Task<FinanceSummaryDto> Handle(GetFinanceSummaryQuery request, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var payments = await _db.Payments
                .Select(p => new { p.Direction, p.Amount, p.PaymentDate })
                .ToListAsync(ct);

            decimal inMonth = 0, outMonth = 0, inTotal = 0, outTotal = 0;
            int cntMonth = 0;
            foreach (var p in payments)
            {
                var isIn = p.Direction == PaymentDirection.Incoming;
                if (isIn) inTotal += p.Amount; else outTotal += p.Amount;
                if (p.PaymentDate >= monthStart)
                {
                    if (isIn) inMonth += p.Amount; else outMonth += p.Amount;
                    cntMonth++;
                }
            }

            return new FinanceSummaryDto
            {
                CashInMonth = inMonth,
                CashOutMonth = outMonth,
                NetMonth = inMonth - outMonth,
                CashInTotal = inTotal,
                CashOutTotal = outTotal,
                PaymentCountMonth = cntMonth
            };
        }
    }
}
