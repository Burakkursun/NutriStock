using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Documents;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Sprint 10 — irsaliye / satış / iade / sayım belgeleri.
    ///   GET  /api/Documents             — list (search + filter + paging)
    ///   GET  /api/Documents/{id}        — single, with line detail
    ///   POST /api/Documents             — create + auto-apply stock movements
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class DocumentsController : ControllerBase
    {
        private readonly IMediator _mediator;
        public DocumentsController(IMediator mediator) { _mediator = mediator; }

        [HttpGet]
        public async Task<IActionResult> List(
            [FromQuery] string? search = null,
            [FromQuery] string? documentType = null,
            [FromQuery] Guid? partyId = null,
            [FromQuery] DateTime? from = null,
            [FromQuery] DateTime? to = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 30)
        {
            var items = await _mediator.Send(new GetDocumentsQuery(
                search, documentType, partyId, from, to, page, pageSize));
            return Ok(new { success = true, items });
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var doc = await _mediator.Send(new GetDocumentByIdQuery(id));
            if (doc == null)
                return NotFound(new { success = false, message = "Belge bulunamadı." });
            return Ok(new { success = true, document = doc });
        }

        [HttpPost]
        [Authorize(Policy = "CanOperate")]
        public async Task<IActionResult> Create([FromBody] CreateDocumentCommand cmd)
        {
            if (cmd == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            try
            {
                var created = await _mediator.Send(cmd);
                return Ok(new { success = true, document = created });
            }
            catch (ArgumentException ax)
            {
                return BadRequest(new { success = false, message = ax.Message });
            }
        }

        // ─── Faz 4B — e-İrsaliye (UBL-TR) XML çıktısı ───
        // GET /api/Documents/{id}/ubl.xml → entegratöre/arşive hazır UBL-TR.
        [HttpGet("{id:guid}/ubl.xml")]
        public async Task<IActionResult> ExportUbl(Guid id)
        {
            var xml = await _mediator.Send(new GetDocumentUblQuery(id));
            if (xml == null)
                return NotFound(new { success = false, message = "Belge bulunamadı." });

            var fileName = "eirsaliye-" + id.ToString("N")[..8] + ".xml";
            return File(System.Text.Encoding.UTF8.GetBytes(xml), "application/xml", fileName);
        }

        // Faz 4H — GET /api/Documents/{id}/efatura.xml → UBL-TR "Invoice" (e-Fatura hazır).
        // Yapısal geçerli XML; canlı gönderim için GİB entegratörü gerekir.
        [HttpGet("{id:guid}/efatura.xml")]
        public async Task<IActionResult> ExportInvoiceUbl(Guid id)
        {
            var xml = await _mediator.Send(new GetInvoiceUblQuery(id));
            if (xml == null)
                return NotFound(new { success = false, message = "Belge bulunamadı." });

            var fileName = "efatura-" + id.ToString("N")[..8] + ".xml";
            return File(System.Text.Encoding.UTF8.GetBytes(xml), "application/xml", fileName);
        }

        // Sprint 14 — Cancel/delete a document and reverse its stock effects.
        // Optional ?reason=Yanlış girildi query param feeds the Note on the
        // compensating Transaction rows.
        [HttpDelete("{id:guid}")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Delete(Guid id, [FromQuery] string? reason = null)
        {
            var result = await _mediator.Send(new DeleteDocumentCommand(id, reason));
            if (!result.Success)
                return NotFound(new { success = false, message = result.Message });
            return Ok(new
            {
                success = true,
                message = result.Message,
                compensatingTransactions = result.CompensatingTransactions
            });
        }
    }
}
