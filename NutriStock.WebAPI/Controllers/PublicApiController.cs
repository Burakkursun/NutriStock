using System.Linq;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;
using NutriStock.Application.Inventory.Commands;
using NutriStock.WebAPI.Filters;

namespace NutriStock.WebAPI.Controllers
{
    // Faz 4E — Open API: dış sistem entegrasyonu (Trendyol/Shopify/ERP).
    // JWT yerine X-Api-Key ile korunur (RequireApiKey filtresi). FallbackPolicy
    // default-deny olduğu için sınıf [AllowAnonymous] — yetkiyi filtre yapar.
    [ApiController]
    [Route("api/public")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("publicapi")]
    public class PublicApiController : ControllerBase
    {
        private readonly IApplicationDbContext _db;
        private readonly IMediator _mediator;
        public PublicApiController(IApplicationDbContext db, IMediator mediator)
        {
            _db = db;
            _mediator = mediator;
        }

        // GET /api/public/inventory?search=&page=&pageSize=
        [HttpGet("inventory")]
        [RequireApiKey]
        public async Task<IActionResult> Inventory(string? search = null, int page = 1, int pageSize = 50)
        {
            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 200) pageSize = 50;

            var q = _db.Products.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                q = q.Where(p => p.Name.Contains(s) || p.Barcode.Contains(s));
            }

            var total = await q.CountAsync();
            var items = await q
                .OrderBy(p => p.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new
                {
                    p.Barcode,
                    p.Name,
                    unit = p.Unit.ToString(),
                    totalQuantity = _db.StockBatches.Where(b => b.ProductId == p.Id)
                        .Sum(b => (decimal?)b.Quantity) ?? 0m,
                    p.MinStockLevel,
                    p.Category,
                    p.Brand,
                    p.Sku,
                    p.UnitPrice
                })
                .ToListAsync();

            return Ok(new { success = true, page, pageSize, totalCount = total, items });
        }

        // GET /api/public/product/{barcode} → detay + partiler (lot / SKT)
        [HttpGet("product/{barcode}")]
        [RequireApiKey]
        public async Task<IActionResult> Product(string barcode)
        {
            var p = await _db.Products.FirstOrDefaultAsync(x => x.Barcode == barcode);
            if (p == null) return NotFound(new { success = false, message = "Ürün bulunamadı." });

            var batches = await _db.StockBatches
                .Where(b => b.ProductId == p.Id)
                .OrderBy(b => b.ExpirationDate)
                .Select(b => new { b.Quantity, expirationDate = b.ExpirationDate, lotNumber = b.LotNumber })
                .ToListAsync();

            return Ok(new
            {
                success = true,
                product = new
                {
                    p.Barcode, p.Name, unit = p.Unit.ToString(), p.MinStockLevel,
                    p.Category, p.Brand, p.Sku, p.UnitPrice,
                    totalQuantity = batches.Sum(b => b.Quantity),
                    batches
                }
            });
        }

        // POST /api/public/stock (write kapsamı) → mevcut AddStockCommand'ı yeniden kullanır.
        [HttpPost("stock")]
        [RequireApiKey(Scope = "write")]
        public async Task<IActionResult> AddStock([FromBody] AddStockCommand command)
        {
            if (command == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(command);
            return result > 0
                ? Ok(new { success = true })
                : StatusCode(500, new { success = false, message = "Kaydedilemedi." });
        }
    }
}
