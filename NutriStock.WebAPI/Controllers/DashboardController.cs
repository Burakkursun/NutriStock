using MediatR;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Dashboard.Queries;
using System.Threading.Tasks;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Read-only endpoints powering the mobile Dashboard tab.
    /// Lives on its own route (/api/Dashboard) so analytics concerns stay
    /// cleanly separated from the inventory CRUD surface.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly IMediator _mediator;

        public DashboardController(IMediator mediator)
        {
            _mediator = mediator;
        }

        // GET /api/Dashboard/summary
        // Returns total inventory value, product counts, active locations,
        // and the low-stock alert list in a single call.
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary()
        {
            var summary = await _mediator.Send(new GetDashboardSummaryQuery());
            return Ok(summary);
        }
    }
}
