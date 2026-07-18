using MediatR;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Reports;
using NutriStock.Application.Reports.Queries;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Reports endpoints. First entry: monthly Z-Report.
    /// More to come in Sprint 5B (daily AI-style recommendations).
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class ReportsController : ControllerBase
    {
        private readonly IMediator _mediator;

        public ReportsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// GET /api/Reports/monthly?year=2026&month=5
        /// Both query params optional — defaults to current UTC month.
        /// </summary>
        [HttpGet("monthly")]
        public async Task<IActionResult> GetMonthly(
            [FromQuery] int? year,
            [FromQuery] int? month)
        {
            var result = await _mediator.Send(new GetMonthlyReportQuery(year, month));
            return Ok(result);
        }

        /// <summary>
        /// Sprint 12 — şantiye / bölge raporu.
        ///   GET /api/Reports/zones?from=2026-06-01&to=2026-07-01
        /// Both params optional — defaults to current UTC month (half-open).
        /// </summary>
        [HttpGet("zones")]
        public async Task<IActionResult> GetZones(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to)
        {
            var f = from ?? new DateTime(System.DateTime.UtcNow.Year, System.DateTime.UtcNow.Month, 1);
            var t = to   ?? f.AddMonths(1);
            var result = await _mediator.Send(new GetZoneReportQuery(f, t));
            return Ok(new { success = true, report = result });
        }

        // ─── Faz 4A — ileri raporlar ───

        /// <summary>GET /api/Reports/abc — ABC analizi (değere göre A/B/C sınıf).</summary>
        [HttpGet("abc")]
        public async Task<IActionResult> Abc()
        {
            var result = await _mediator.Send(new GetAbcAnalysisQuery());
            return Ok(new { success = true, report = result });
        }

        /// <summary>GET /api/Reports/turnover?from=&to= — stok devir hızı.</summary>
        [HttpGet("turnover")]
        public async Task<IActionResult> Turnover([FromQuery] DateTime? from, [FromQuery] DateTime? to)
        {
            var result = await _mediator.Send(new GetTurnoverReportQuery(from, to));
            return Ok(new { success = true, report = result });
        }

        /// <summary>GET /api/Reports/valuation — envanter değerlemesi (kategori/depo kırılımı).</summary>
        [HttpGet("valuation")]
        public async Task<IActionResult> Valuation()
        {
            var result = await _mediator.Send(new GetValuationReportQuery());
            return Ok(new { success = true, report = result });
        }

        /// <summary>
        /// Faz 4F — GET /api/Reports/expiry?withinDays=30&search=lot
        /// Parti/SKT izlenebilirlik (FEFO): en yakın son-kullanma önce. GS1-128
        /// lot verisini değerlendirir; geri çağırma ve SKT yönetimi için.
        /// </summary>
        [HttpGet("expiry")]
        public async Task<IActionResult> Expiry([FromQuery] int? withinDays, [FromQuery] string? search)
        {
            var rows = await _mediator.Send(new GetExpiryReportQuery(withinDays, search));
            return Ok(new { success = true, rows });
        }

        /// <summary>Faz 4G — GET /api/Reports/finance — nakit akışı özeti (tahsilat/tediye).</summary>
        [HttpGet("finance")]
        public async Task<IActionResult> Finance()
        {
            var summary = await _mediator.Send(new GetFinanceSummaryQuery());
            return Ok(new { success = true, summary });
        }

        /// <summary>GET /api/Reports/analytics.xlsx?from=&to= — 3 sekmeli Excel.</summary>
        [HttpGet("analytics.xlsx")]
        public async Task<IActionResult> ExportAnalytics([FromQuery] DateTime? from, [FromQuery] DateTime? to)
        {
            var bytes = await _mediator.Send(new ExportAnalyticsQuery(from, to));
            var fileName = "nutristock-analiz-" + System.DateTime.UtcNow.ToString("yyyyMMdd") + ".xlsx";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
    }
}
