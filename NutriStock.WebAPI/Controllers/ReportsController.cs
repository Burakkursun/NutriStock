using MediatR;
using Microsoft.AspNetCore.Mvc;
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
    }
}
