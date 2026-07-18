using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Users;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Faz 0 — kullanıcı yönetimi (yalnız Admin).
    ///
    ///   GET  /api/Users                     — hesap listesi (parola hash'i asla dönmez)
    ///   PUT  /api/Users/{id}                — ad / rol / aktiflik güncelle
    ///   POST /api/Users/{id}/reset-password — geçici parola ata (ilk girişte değişim zorunlu)
    ///
    /// Yeni hesap açma POST /api/Auth/register'da kalır (Sprint 5D).
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class UsersController : ControllerBase
    {
        private readonly IMediator _mediator;

        public UsersController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var users = await _mediator.Send(new GetUsersQuery());
            return Ok(new { success = true, users });
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUserRequest body)
        {
            var actingId = GetUserId();
            if (actingId == null)
                return Unauthorized(new { success = false, message = "Token geçersiz." });

            var result = await _mediator.Send(new UpdateUserCommand
            {
                ActingUserId = actingId.Value,
                TargetUserId = id,
                FullName = body?.FullName,
                Role = body?.Role,
                IsActive = body?.IsActive
            });

            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            return Ok(new { success = true, message = result.Message });
        }

        [HttpPost("{id:guid}/reset-password")]
        public async Task<IActionResult> ResetPassword(Guid id, [FromBody] ResetPasswordRequest body)
        {
            var actingId = GetUserId();
            if (actingId == null)
                return Unauthorized(new { success = false, message = "Token geçersiz." });

            var result = await _mediator.Send(new ResetPasswordCommand
            {
                ActingUserId = actingId.Value,
                TargetUserId = id,
                NewPassword = body?.NewPassword ?? string.Empty
            });

            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            return Ok(new { success = true, message = result.Message });
        }

        private Guid? GetUserId()
        {
            var sub = User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)
                      ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(sub, out var id) ? id : null;
        }

        public class UpdateUserRequest
        {
            public string? FullName { get; set; }
            public string? Role { get; set; }
            public bool? IsActive { get; set; }
        }

        public class ResetPasswordRequest
        {
            public string? NewPassword { get; set; }
        }
    }
}
