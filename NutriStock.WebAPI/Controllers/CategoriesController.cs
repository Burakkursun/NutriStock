using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Categories;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Faz 1 (Sprint 1C) — kategori yönetimi.
    ///
    ///   GET  /api/Categories         — distinct kategori + ürün sayısı (tüm roller;
    ///                                  stok girişi formunun öneri listesi de budur)
    ///   POST /api/Categories/rename  — {from, to}: yeniden adlandır / birleştir (Yönetici+)
    ///   POST /api/Categories/clear   — {name}: kategoriyi ürünlerden kaldır (Yönetici+)
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class CategoriesController : ControllerBase
    {
        private readonly IMediator _mediator;

        public CategoriesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var categories = await _mediator.Send(new GetCategoriesQuery());
            return Ok(new { success = true, categories });
        }

        [HttpPost("rename")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Rename([FromBody] RenameCategoryCommand cmd)
        {
            if (cmd == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(cmd);
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });
            return Ok(new { success = true, message = result.Message, affected = result.AffectedProducts });
        }

        [HttpPost("clear")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Clear([FromBody] ClearCategoryCommand cmd)
        {
            if (cmd == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(cmd);
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });
            return Ok(new { success = true, message = result.Message, affected = result.AffectedProducts });
        }
    }
}
