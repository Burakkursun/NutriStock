using MediatR;
using Microsoft.AspNetCore.Authorization;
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
        private readonly IWebHostEnvironment _env;
        private readonly NutriStock.Application.Interfaces.IWebhookDispatcher _webhooks;

        public InventoryController(
            IMediator mediator,
            IWebHostEnvironment env,
            NutriStock.Application.Interfaces.IWebhookDispatcher webhooks)
        {
            _mediator = mediator;
            _env = env;
            _webhooks = webhooks;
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
            [FromQuery] int pageSize = 30,
            [FromQuery] Guid? warehouseId = null,
            [FromQuery] string? category = null)
        {
            var result = await _mediator.Send(new GetInventoryQuery(
                search,
                lowStockOnly,
                expiringWithinDays,
                shelfCode,
                sortBy,
                sortDir,
                page,
                pageSize,
                warehouseId,
                category));
            return Ok(result);
        }

        // ─── Faz 1 (Sprint 1B): ürünün raf dağılımı ───
        // Transfer ekranının "nereden" seçicisi: bu ürün hangi depo/rafta
        // ne kadar var? GET /api/Inventory/{id}/shelves
        [HttpGet("{id:guid}/shelves")]
        public async Task<IActionResult> GetProductShelves(Guid id)
        {
            var shelves = await _mediator.Send(
                new NutriStock.Application.Warehouses.GetProductShelvesQuery(id));
            return Ok(new { success = true, shelves });
        }

        // ─── Faz 1 (Sprint 1B): raflar arası transfer ───
        // POST /api/Inventory/transfer
        // FEFO dilimleriyle taşır (SKT + alış fiyatı korunur), OUT+IN
        // Transaction yazar (Reason=Transfer — raporlar satış saymaz).
        [HttpPost("transfer")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Transfer([FromBody] TransferStockCommand command)
        {
            if (command == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(command);
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            return Ok(new
            {
                success = true,
                message = result.Message,
                moved = result.Moved,
                from = result.FromLabel,
                to = result.ToLabel
            });
        }

        // 2. YENİ STOK EKLE — POST /api/Inventory
        // Handler returns 1 on success, 0 if SaveChangesAsync persisted nothing.
        // We translate 0 into a 500 so the mobile client can distinguish a true
        // success from a silent no-op.
        [HttpPost]
        [Authorize(Policy = "CanOperate")]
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

            // Faz 4E: dış sistemlere bildir (fire-and-forget).
            _webhooks.Enqueue("stock.added", new
            {
                command.Barcode, command.Name, command.Quantity,
                command.Unit, command.Location, command.LotNumber
            });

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
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> AdjustQuantity(
            Guid id,
            [FromBody] AdjustQuantityDto body)
        {
            if (body == null)
                return BadRequest(new { success = false, message = "Body required." });

            // ─── Sprint 6: parse optional Reason string into the enum ───
            // Front-end sends "Sale" / "Return" / "Waste" / "Transfer" /
            // "CountAdjust" / "Initial" / "Other" as a string. Unknown values
            // fall back to null so the handler picks a sensible default.
            NutriStock.Domain.Enums.TransactionReason? reason = null;
            if (!string.IsNullOrWhiteSpace(body.Reason)
                && Enum.TryParse<NutriStock.Domain.Enums.TransactionReason>(
                       body.Reason, ignoreCase: true, out var parsed))
            {
                reason = parsed;
            }

            var result = await _mediator.Send(new UpdateStockQuantityCommand
            {
                ProductId = id,
                Delta = body.Delta,
                Reason = reason,
                Note = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim(),
                Recipient       = string.IsNullOrWhiteSpace(body.Recipient)       ? null : body.Recipient.Trim(),
                Requester       = string.IsNullOrWhiteSpace(body.Requester)       ? null : body.Requester.Trim(),
                DestinationZone = string.IsNullOrWhiteSpace(body.DestinationZone) ? null : body.DestinationZone.Trim()
            });

            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });

            _webhooks.Enqueue("stock.adjusted", new
            {
                productId = result.ProductId, delta = body.Delta, newTotal = result.NewTotal
            });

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
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> DeleteProduct(Guid id)
        {
            var result = await _mediator.Send(new DeleteProductCommand { ProductId = id });

            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });

            _webhooks.Enqueue("product.deleted", new { productId = result.ProductId });

            return Ok(new
            {
                success = true,
                id = result.ProductId,
                batchesZeroed = result.BatchesZeroed,
                message = result.Message
            });
        }

        // 6. ÜRÜN DÜZENLE — PUT /api/Inventory/{id}
        // Ürün detaylarını (ad, birim, fiyat, min-stok, katalog) günceller.
        // Miktar burada DEĞİŞMEZ (o /adjust ucundan). Barkod anahtar olduğu
        // için değiştirilmez.
        [HttpPut("{id:guid}")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> UpdateProduct(
            Guid id,
            [FromBody] NutriStock.Application.Inventory.Commands.UpdateProductCommand command)
        {
            if (command == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            command.ProductId = id;
            var result = await _mediator.Send(command);

            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });

            _webhooks.Enqueue("product.updated", new { productId = result.ProductId, command.Name });

            return Ok(new { success = true, id = result.ProductId, message = result.Message });
        }

        // ─── Sprint 14: EXCEL EXPORT — GET /api/Inventory/export.xlsx ───
        // Aynı search/filter parametrelerini kabul eder, .xlsx döner.
        [HttpGet("export.xlsx")]
        public async Task<IActionResult> ExportXlsx(
            [FromQuery] string? search = null,
            [FromQuery] bool lowStockOnly = false,
            [FromQuery] int? expiringWithinDays = null,
            [FromQuery] string? shelfCode = null)
        {
            var bytes = await _mediator.Send(new NutriStock.Application.Inventory.Queries
                .ExportInventoryQuery(search, lowStockOnly, expiringWithinDays, shelfCode));

            var fileName = "envanter-" + System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".xlsx";
            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }

        // ─── Sprint 9: EXCEL IMPORT — POST /api/Inventory/import ───
        // Multipart upload of an .xlsx file. The backend parses the workbook,
        // auto-picks a product master sheet (or honours the optional
        // ?sheet= query param), and upserts every row into Products +
        // StockBatches. Returns a per-row summary so the mobile UI can show
        // "327 new, 45 updated, 12 errors". Up to 25 MB per file.
        [HttpPost("import")]
        [Authorize(Policy = "CanManage")]
        [RequestSizeLimit(25 * 1024 * 1024)]
        public async Task<IActionResult> ImportExcel(
            IFormFile? file,
            [FromQuery] string? sheet = null)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { success = false, message = "Dosya gönderilmedi." });

            var ext = System.IO.Path.GetExtension(file.FileName)?.ToLowerInvariant();
            if (ext != ".xlsx" && ext != ".xlsm")
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Sadece .xlsx ve .xlsm desteklenir. Aldığım: " + (ext ?? "(uzantısız)")
                });
            }

            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                await file.CopyToAsync(ms);
                bytes = ms.ToArray();
            }

            var result = await _mediator.Send(new ImportInventoryCommand
            {
                FileBytes = bytes,
                SheetName = sheet
            });

            if (!result.Success)
                return BadRequest(new
                {
                    success = false,
                    message = result.Message,
                    sheetUsed = result.SheetUsed,
                    errors = result.Errors
                });

            return Ok(new
            {
                success = true,
                message = result.Message,
                sheetUsed = result.SheetUsed,
                rowsRead = result.RowsRead,
                created = result.Created,
                updated = result.Updated,
                skipped = result.Skipped,
                errors = result.Errors
            });
        }

        // ─────────────────────────────────────────────────────────────
        // Faz 1 (Sprint 1C): ürün fotoğrafı.
        //
        // Dosyalar wwwroot'a DEĞİL App_Data/product-images/ altına yazılır
        // ve yetkili GET endpoint'i üzerinden servis edilir — statik dosya
        // middleware'i auth'u atlar, varsayılan-kapalı ilkemizi bozardı.
        // Dosya adı her zaman "{productId}{uzantı}" — kullanıcı girdisinden
        // asla path üretilmez (path traversal kapalı).
        // ─────────────────────────────────────────────────────────────

        private string ImageDir()
        {
            var dir = Path.Combine(_env.ContentRootPath, "App_Data", "product-images");
            Directory.CreateDirectory(dir);
            return dir;
        }

        // FOTOĞRAF YÜKLE — POST /api/Inventory/{id}/image (multipart "file")
        [HttpPost("{id:guid}/image")]
        [Authorize(Policy = "CanOperate")]
        [RequestSizeLimit(8 * 1024 * 1024)]
        public async Task<IActionResult> UploadImage(Guid id, IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { success = false, message = "Dosya gönderilmedi." });

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
            var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            if (ext == null || !allowed.Contains(ext))
                return BadRequest(new { success = false, message = "Sadece JPG, PNG ve WebP desteklenir." });

            var result = await _mediator.Send(new SetProductImageCommand
            {
                ProductId = id,
                FileExtension = ext
            });
            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });

            // Eski görsel farklı uzantıdaysa temizle, yenisini yaz.
            var dir = ImageDir();
            foreach (var old in Directory.GetFiles(dir, id + ".*"))
            {
                if (!old.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                    System.IO.File.Delete(old);
            }

            var path = Path.Combine(dir, id + ext);
            using (var fs = new FileStream(path, FileMode.Create))
            {
                await file.CopyToAsync(fs);
            }

            return Ok(new { success = true, message = "Fotoğraf kaydedildi." });
        }

        // FOTOĞRAF GETİR — GET /api/Inventory/{id}/image
        [HttpGet("{id:guid}/image")]
        public IActionResult GetImage(Guid id)
        {
            var dir = ImageDir();
            var match = Directory.GetFiles(dir, id + ".*").FirstOrDefault();
            if (match == null)
                return NotFound(new { success = false, message = "Bu ürünün fotoğrafı yok." });

            var contentType = Path.GetExtension(match).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };
            return PhysicalFile(match, contentType);
        }

        // FOTOĞRAF SİL — DELETE /api/Inventory/{id}/image
        [HttpDelete("{id:guid}/image")]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> DeleteImage(Guid id)
        {
            var result = await _mediator.Send(new SetProductImageCommand
            {
                ProductId = id,
                FileExtension = null   // null → görseli kaldır
            });
            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });

            foreach (var f in Directory.GetFiles(ImageDir(), id + ".*"))
                System.IO.File.Delete(f);

            return Ok(new { success = true, message = "Fotoğraf kaldırıldı." });
        }

        // ─── Sprint 21: WIPE INVENTORY — POST /api/Inventory/wipe ───
        // Yanlış içe aktarma sonrası kullanıcı tek tek 1500 ürünü silemez.
        // Bu endpoint Products + StockBatches + Transactions tablolarını
        // topluca temizler. Confirmation alanı 'WIPE' yazılmadan çalışmaz.
        // Faz 0: en yıkıcı endpoint — yalnız Admin çağırabilir.
        [HttpPost("wipe")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> WipeInventory([FromBody] WipeInventoryRequest body)
        {
            var result = await _mediator.Send(new WipeInventoryCommand
            {
                Confirmation = body?.Confirmation ?? string.Empty
            });

            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            return Ok(new
            {
                success = true,
                message = result.Message,
                productsDeleted     = result.ProductsDeleted,
                batchesDeleted      = result.BatchesDeleted,
                transactionsDeleted = result.TransactionsDeleted
            });
        }

        public class WipeInventoryRequest
        {
            public string Confirmation { get; set; } = string.Empty;
        }
    }

    /// <summary>
    /// Tiny wire-DTO so the request body for /adjust is a JSON object,
    /// which keeps the API explorer / Swagger UX intuitive.
    /// </summary>
    public class AdjustQuantityDto
    {
        public decimal Delta { get; set; }

        // ─── Sprint 6: optional adjustment metadata ───
        // Reason as a string from the mobile client:
        //   "Sale" | "Return" | "Waste" | "Transfer" | "CountAdjust" | "Initial" | "Other"
        // Parsing happens controller-side. If omitted or unknown, the handler
        // falls back to a sensible default (Sale for negative, Initial for positive).
        public string? Reason { get; set; }

        // Optional free-text annotation, capped at 500 chars by the DB.
        public string? Note { get; set; }

        // ─── Sprint 11 — Stok Çıkış kim/nereye/kim için (optional) ───
        public string? Recipient       { get; set; }
        public string? Requester       { get; set; }
        public string? DestinationZone { get; set; }
    }
}
