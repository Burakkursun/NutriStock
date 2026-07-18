using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Stocktake;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Faz 3B — Fiziksel Sayım Oturumları.
    ///   GET    /api/Stocktake                    — oturum listesi
    ///   GET    /api/Stocktake/{id}               — detay + kalemler + fark
    ///   POST   /api/Stocktake                    — oturum aç              [CanOperate]
    ///   POST   /api/Stocktake/{id}/count         — kalem say (ekle/güncelle) [CanOperate]
    ///   DELETE /api/Stocktake/{id}/count/{cid}   — kalem çıkar            [CanOperate]
    ///   POST   /api/Stocktake/{id}/complete      — onayla → stok düzelt   [CanManage]
    ///   POST   /api/Stocktake/{id}/cancel        — iptal                  [CanOperate]
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class StocktakeController : ControllerBase
    {
        private readonly IMediator _mediator;
        public StocktakeController(IMediator mediator) { _mediator = mediator; }

        [HttpGet]
        public async Task<IActionResult> List([FromQuery] string? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 30)
        {
            var items = await _mediator.Send(new GetStocktakeSessionsQuery(status, page, pageSize));
            return Ok(new { success = true, items });
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var s = await _mediator.Send(new GetStocktakeSessionByIdQuery(id));
            if (s == null) return NotFound(new { success = false, message = "Oturum bulunamadı." });
            return Ok(new { success = true, session = s });
        }

        [HttpPost]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Create([FromBody] CreateStocktakeSessionCommand cmd)
        {
            var r = await _mediator.Send(cmd ?? new CreateStocktakeSessionCommand());
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message, id = r.Id });
        }

        [HttpPost("{id:guid}/count")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Count(Guid id, [FromBody] UpsertStocktakeCountCommand cmd)
        {
            if (cmd == null) return BadRequest(new { success = false, message = "Body gerekli." });
            cmd.SessionId = id;
            var r = await _mediator.Send(cmd);
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message });
        }

        [HttpDelete("{id:guid}/count/{cid:guid}")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> DeleteCount(Guid id, Guid cid)
        {
            var r = await _mediator.Send(new DeleteStocktakeCountCommand(id, cid));
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message });
        }

        [HttpPost("{id:guid}/complete")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Complete(Guid id)
        {
            var r = await _mediator.Send(new CompleteStocktakeSessionCommand(id));
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message });
        }

        [HttpPost("{id:guid}/cancel")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Cancel(Guid id)
        {
            var r = await _mediator.Send(new CancelStocktakeSessionCommand(id));
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message });
        }
    }
}
