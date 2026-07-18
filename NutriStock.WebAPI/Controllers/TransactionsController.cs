using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Transactions.Commands;

namespace NutriStock.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TransactionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public TransactionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("out")]
    [Authorize(Policy = "CanOperate")]
    public async Task<IActionResult> WithdrawStock([FromBody] WithdrawStockCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(new { success = result });
    }
}
