using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.PurchaseOrders;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Faz 3A — Satın Alma Siparişi (PO).
    ///   GET    /api/PurchaseOrders                  — liste (arama/durum/cari)
    ///   GET    /api/PurchaseOrders/{id}             — detay + kalemler
    ///   POST   /api/PurchaseOrders                  — oluştur (taslak)         [CanOperate]
    ///   PUT    /api/PurchaseOrders/{id}/status      — Taslak↔Gönderildi        [CanOperate]
    ///   POST   /api/PurchaseOrders/{id}/receive     — mal kabul → stok         [CanOperate]
    ///   POST   /api/PurchaseOrders/{id}/cancel      — iptal                    [CanManage]
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class PurchaseOrdersController : ControllerBase
    {
        private readonly IMediator _mediator;
        public PurchaseOrdersController(IMediator mediator) { _mediator = mediator; }

        [HttpGet]
        public async Task<IActionResult> List(
            [FromQuery] string? search = null,
            [FromQuery] string? status = null,
            [FromQuery] Guid? partyId = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 30)
        {
            var items = await _mediator.Send(new GetPurchaseOrdersQuery(search, status, partyId, page, pageSize));
            return Ok(new { success = true, items });
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var po = await _mediator.Send(new GetPurchaseOrderByIdQuery(id));
            if (po == null) return NotFound(new { success = false, message = "Sipariş bulunamadı." });
            return Ok(new { success = true, order = po });
        }

        [HttpPost]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Create([FromBody] CreatePurchaseOrderCommand cmd)
        {
            if (cmd == null) return BadRequest(new { success = false, message = "Body gerekli." });
            var r = await _mediator.Send(cmd);
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message, id = r.Id });
        }

        [HttpPut("{id:guid}/status")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] StatusBody body)
        {
            var r = await _mediator.Send(new UpdatePurchaseOrderStatusCommand { Id = id, Status = body?.Status ?? "" });
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message });
        }

        [HttpPost("{id:guid}/receive")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Receive(Guid id, [FromBody] ReceivePurchaseOrderCommand cmd)
        {
            if (cmd == null) return BadRequest(new { success = false, message = "Body gerekli." });
            cmd.Id = id;
            var r = await _mediator.Send(cmd);
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message });
        }

        [HttpPost("{id:guid}/cancel")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Cancel(Guid id)
        {
            var r = await _mediator.Send(new CancelPurchaseOrderCommand(id));
            if (!r.Success) return BadRequest(new { success = false, message = r.Message });
            return Ok(new { success = true, message = r.Message });
        }

        public class StatusBody { public string? Status { get; set; } }
    }
}
