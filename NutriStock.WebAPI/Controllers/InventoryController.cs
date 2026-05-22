using MediatR;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Inventory.Commands;
using NutriStock.Application.Inventory.Queries;
using System;
using System.Threading.Tasks;

namespace NutriStock.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class InventoryController : ControllerBase
    {
        private readonly IMediator _mediator;

        public InventoryController(IMediator mediator)
        {
            _mediator = mediator;
        }

        // 1. ENVANTER LİSTESİ — GET /api/Inventory
        // Sprint 5C: query string ile search + filter + pagination.
        //   ?search=elma&page=1&pageSize=30&lowStockOnly=false
        //   &expiringWithinDays=7&shelfCode=A-1&sortBy=name&sortDir=asc
        // Hepsi opsiyonel; verilmezse Page=1, PageSize=30, sıralama=name asc.
        [HttpGet]
        public async Task<IActionResult> GetInventory(
            [FromQuery] string? search = null,
            [FromQuery] bool lowStockOnly = false,
            [FromQuery] int? expiringWithinDays = null,
            [FromQuery] string? shelfCode = null,
            [FromQuery] string? sortBy = null,
            [FromQuery] string? sortDir = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 30)
        {
            var result = await _mediator.Send(new GetInventoryQuery(
                search,
                lowStockOnly,
                expiringWithinDays,
                shelfCode,
                sortBy,
                sortDir,
                page,
                pageSize));
            return Ok(result);
        }

        // 2. YENİ STOK EKLE — POST /api/Inventory
        // Handler returns 1 on success, 0 if SaveChangesAsync persisted nothing.
        // We translate 0 into a 500 so the mobile client can distinguish a true
        // success from a silent no-op.
        [HttpPost]
        public async Task<IActionResult> AddStock([FromBody] AddStockCommand command)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var result = await _mediator.Send(command);

            if (result <= 0)
            {
                return StatusCode(500, new
                {
                    success = false,
                    id = 0,
                    message = "Stok eklenemedi: veritabanı herhangi bir satır yazmadı."
                });
            }

            return Ok(new { success = true, id = result });
        }

        // 3. KONUMLAR — GET /api/Inventory/locations
        // Returns distinct {shelfCode, warehouseName} pairs for the mobile
        // AddStockScreen Location-field autocomplete.
        [HttpGet("locations")]
        public async Task<IActionResult> GetLocations()
        {
            var locations = await _mediator.Send(new GetLocationsQuery());
            return Ok(locations);
        }

        // 4. HIZLI STOK GÜNCELLE — POST /api/Inventory/{id}/adjust
        // Body: { "delta": +1 } or { "delta": -1 } (or any other delta value).
        // Positive  → adds to the most recently received batch.
        // Negative  → FIFO-deducts from earliest-expiring batches, clamped at 0.
        [HttpPost("{id:guid}/adjust")]
        public async Task<IActionResult> AdjustQuantity(
            Guid id,
            [FromBody] AdjustQuantityDto body)
        {
            if (body == null)
                return BadRequest(new { success = false, message = "Body required." });

            var result = await _mediator.Send(new UpdateStockQuantityCommand
            {
                ProductId = id,
                Delta = body.Delta
            });

            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });

            return Ok(new
            {
                success = true,
                id = result.ProductId,
                newTotal = result.NewTotal,
                message = result.Message
            });
        }

        // 5. SOFT DELETE — DELETE /api/Inventory/{id}
        // Zeros every batch belonging to the product. Returns success even if
        // the product was already empty (idempotent).
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteProduct(Guid id)
        {
            var result = await _mediator.Send(new DeleteProductCommand { ProductId = id });

            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });

            return Ok(new
            {
                success = true,
                id = result.ProductId,
                batchesZeroed = result.BatchesZeroed,
                message = result.Message
            });
        }
    }

    /// <summary>
    /// Tiny wire-DTO so the request body for /adjust is a JSON object,
    /// which keeps the API explorer / Swagger UX intuitive.
    /// </summary>
    public class AdjustQuantityDto
    {
        public decimal Delta { get; set; }
    }
}
