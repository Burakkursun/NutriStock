using MediatR;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Insights.Queries;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Sprint 5B — Daily insights + recommendations.
    /// Powers the Dashboard's "Bugün" mini-bar and the "Akıllı Tavsiyeler"
    /// section directly underneath it.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class InsightsController : ControllerBase
    {
        private readonly IMediator _mediator;

        public InsightsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// GET /api/Insights/today — bugünün hareketleri + tavsiyeler.
        /// </summary>
        [HttpGet("today")]
        public async Task<IActionResult> GetToday()
        {
            var result = await _mediator.Send(new GetDailyInsightsQuery());
            return Ok(result);
        }
    }
}
