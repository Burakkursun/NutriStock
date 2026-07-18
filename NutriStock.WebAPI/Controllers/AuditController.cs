using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Audit;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Faz 1 (Sprint 1D) — denetim izi (yalnız Admin).
    ///
    ///   GET /api/Audit          — filtrelenebilir log listesi
    ///       ?search=&action=&failedOnly=&from=&to=&page=&pageSize=
    ///   GET /api/Audit/actions  — filtre çipleri için işlem adları
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AuditController : ControllerBase
    {
        private readonly IMediator _mediator;

        public AuditController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        public async Task<IActionResult> List(
            [FromQuery] string? search = null,
            [FromQuery] string? action = null,
            [FromQuery] bool failedOnly = false,
            [FromQuery] DateTime? from = null,
            [FromQuery] DateTime? to = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 30)
        {
            var result = await _mediator.Send(new GetAuditLogsQuery(
                search, action, failedOnly, from, to, page, pageSize));
            return Ok(result);
        }

        [HttpGet("actions")]
        public async Task<IActionResult> Actions()
        {
            var actions = await _mediator.Send(new GetAuditActionsQuery());
            return Ok(new { success = true, actions });
        }
    }
}
