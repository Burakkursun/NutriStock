using MediatR;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Prices.Commands;

namespace NutriStock.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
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
