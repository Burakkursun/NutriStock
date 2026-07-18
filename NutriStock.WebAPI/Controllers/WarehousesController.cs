using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Warehouses;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Faz 1 (Sprint 1B) — çoklu depo yönetimi.
    ///
    ///   GET    /api/Warehouses                       — depo listesi + stok özeti (tüm roller)
    ///   POST   /api/Warehouses                       — depo aç            (Yönetici+)
    ///   PUT    /api/Warehouses/{id}                  — ad/tip güncelle    (Yönetici+)
    ///   DELETE /api/Warehouses/{id}                  — boş depoyu sil     (Yönetici+)
    ///   GET    /api/Warehouses/{id}/shelves          — raflar + stok özeti (tüm roller)
    ///   POST   /api/Warehouses/{id}/shelves          — raf ekle           (Yönetici+)
    ///   DELETE /api/Warehouses/shelves/{shelfId}     — boş rafı sil       (Yönetici+)
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class WarehousesController : ControllerBase
    {
        private readonly IMediator _mediator;

        public WarehousesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var warehouses = await _mediator.Send(new GetWarehousesQuery());
            return Ok(new { success = true, warehouses });
        }

        [HttpPost]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Create([FromBody] CreateWarehouseCommand cmd)
        {
            if (cmd == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(cmd);
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });
            return Ok(new { success = true, message = result.Message, id = result.Id });
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWarehouseCommand cmd)
        {
            if (cmd == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            cmd.Id = id;
            var result = await _mediator.Send(cmd);
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });
            return Ok(new { success = true, message = result.Message });
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var result = await _mediator.Send(new DeleteWarehouseCommand(id));
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });
            return Ok(new { success = true, message = result.Message });
        }

        [HttpGet("{id:guid}/shelves")]
        public async Task<IActionResult> Shelves(Guid id)
        {
            var shelves = await _mediator.Send(new GetWarehouseShelvesQuery(id));
            if (shelves == null)
                return NotFound(new { success = false, message = "Depo bulunamadı." });
            return Ok(new { success = true, shelves });
        }

        [HttpPost("{id:guid}/shelves")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> CreateShelf(Guid id, [FromBody] CreateShelfRequest body)
        {
            var result = await _mediator.Send(new CreateShelfCommand
            {
                WarehouseId = id,
                ShelfCode = body?.ShelfCode ?? string.Empty
            });
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });
            return Ok(new { success = true, message = result.Message, id = result.Id });
        }

        [HttpDelete("shelves/{shelfId:guid}")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> DeleteShelf(Guid shelfId)
        {
            var result = await _mediator.Send(new DeleteShelfCommand(shelfId));
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });
            return Ok(new { success = true, message = result.Message });
        }

        public class CreateShelfRequest
        {
            public string? ShelfCode { get; set; }
        }
    }
}
