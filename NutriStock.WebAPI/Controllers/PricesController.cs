using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Prices.Commands;

namespace NutriStock.WebAPI.Controllers;

// Faz 0: scraper ağır bir iş başlatır — yalnız Admin tetikleyebilir.
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class PricesController : ControllerBase
{
    private readonly IMediator _mediator;

    public PricesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("sync")]
    public async Task<IActionResult> SyncPrices()
    {
        var result = await _mediator.Send(new SyncPricesCommand());
        return Ok(new { success = result, message = "Price synchronization triggered successfully." });
    }
}
