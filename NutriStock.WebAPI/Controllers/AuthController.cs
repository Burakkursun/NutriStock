using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Auth.Commands;
using NutriStock.Application.Auth.Queries;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Sprint 5D — login + me + register endpoints.
    ///   POST /api/Auth/login    — anonymous; returns token+user on success
    ///   GET  /api/Auth/me       — requires Bearer; returns the current user
    ///   POST /api/Auth/register — admin-only; creates a new staff/admin user
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IMediator _mediator;

        public AuthController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginCommand command)
        {
            if (command == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(command);
            if (result == null)
                return Unauthorized(new { success = false, message = "Kullanıcı adı veya parola hatalı." });

            return Ok(new
            {
                success = true,
                token = result.Token,
                expiresAt = result.ExpiresAt,
                user = result.User
            });
        }

        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> Me()
        {
            // The JWT middleware fills HttpContext.User; the sub claim is the user id.
            var sub = User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)
                      ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!Guid.TryParse(sub, out var userId))
                return Unauthorized(new { success = false, message = "Token geçersiz." });

            var user = await _mediator.Send(new GetMeQuery(userId));
            if (user == null)
                return Unauthorized(new { success = false, message = "Kullanıcı bulunamadı veya pasif." });

            return Ok(new { success = true, user });
        }

        [HttpPost("register")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Register([FromBody] RegisterCommand command)
        {
            if (command == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(command);
            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            return Ok(new { success = true, message = result.Message, user = result.User });
        }
    }
}
