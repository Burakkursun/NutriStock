using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Parties;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Sprint 10 — counterparties (suppliers + customers).
    ///   GET  /api/Parties          — list/search/filter
    ///   POST /api/Parties          — create
    ///   GET  /api/Parties/{id}     — single (not implemented yet; YAGNI)
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class PartiesController : ControllerBase
    {
        private readonly IMediator _mediator;
        public PartiesController(IMediator mediator) { _mediator = mediator; }

        [HttpGet]
        public async Task<IActionResult> List(
            [FromQuery] string? search = null,
            [FromQuery] string? partyType = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var items = await _mediator.Send(new GetPartiesQuery(search, partyType, page, pageSize));
            return Ok(new { success = true, items });
        }

        [HttpPost]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Create([FromBody] CreatePartyCommand cmd)
        {
            if (cmd == null || string.IsNullOrWhiteSpace(cmd.Name))
                return BadRequest(new { success = false, message = "Firma adı zorunludur." });

            var created = await _mediator.Send(cmd);
            return Ok(new { success = true, party = created });
        }

        // ─── Sprint 19: Cari (ledger) ───
        // GET /api/Parties/balances?search=&partyType=Supplier&page=1&pageSize=50
        [HttpGet("balances")]
        public async Task<IActionResult> Balances(
            [FromQuery] string? search = null,
            [FromQuery] string? partyType = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var items = await _mediator.Send(new GetPartyBalancesQuery(search, partyType, page, pageSize));
            return Ok(new { success = true, items });
        }

        // GET /api/Parties/{id}/ledger?take=50
        [HttpGet("{id:guid}/ledger")]
        public async Task<IActionResult> Ledger(Guid id, [FromQuery] int take = 50)
        {
            var dto = await _mediator.Send(new GetPartyLedgerQuery(id, take));
            if (dto == null) return NotFound(new { success = false, message = "Firma bulunamadı." });
            return Ok(new { success = true, ledger = dto });
        }

        // POST /api/Parties/{id}/payment
        // Faz 1: finansal kayıt — Personel değil, Yönetici+ girebilir.
        [HttpPost("{id:guid}/payment")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> AddPayment(Guid id, [FromBody] CreatePaymentCommand body)
        {
            if (body == null)
                return BadRequest(new { success = false, message = "Body gerekli." });
            body.PartyId = id;
            try
            {
                var paymentId = await _mediator.Send(body);
                return Ok(new { success = true, id = paymentId });
            }
            catch (ArgumentException ax)
            {
                return BadRequest(new { success = false, message = ax.Message });
            }
        }
    }
}
