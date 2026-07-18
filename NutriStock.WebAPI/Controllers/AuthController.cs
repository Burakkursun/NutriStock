using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NutriStock.Application.Auth.Commands;
using NutriStock.Application.Auth.Queries;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Sprint 5D — login + me + register.
    /// Faz 0 — refresh + logout + change-password; login/refresh IP başına
    /// hız sınırına tabi ("auth" policy, 10 istek/dk).
    ///
    ///   POST /api/Auth/login            — anonymous; token çifti döner
    ///   POST /api/Auth/refresh          — anonymous; refresh token'ı yeni çiftle takas eder
    ///   POST /api/Auth/logout           — anonymous*; refresh token'ı sunucuda iptal eder
    ///   GET  /api/Auth/me               — Bearer; mevcut kullanıcı
    ///   POST /api/Auth/change-password  — Bearer; kendi parolasını değiştirir
    ///   POST /api/Auth/register         — Admin; yeni hesap açar
    ///
    /// (*) logout anonim çünkü access token süresi geçmiş bir cihaz da
    /// oturumunu kapatabilmeli; refresh token'ın kendisi yetki kanıtıdır.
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
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Login([FromBody] LoginCommand command)
        {
            if (command == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var outcome = await _mediator.Send(command);

            if (outcome.LockedUntilUtc.HasValue)
            {
                var minutes = Math.Max(1, (int)Math.Ceiling(
                    (outcome.LockedUntilUtc.Value - DateTime.UtcNow).TotalMinutes));
                return Unauthorized(new
                {
                    success = false,
                    locked = true,
                    message = $"Çok fazla hatalı deneme. Hesap kilitlendi — {minutes} dakika sonra tekrar deneyin."
                });
            }

            if (!outcome.Success)
                return Unauthorized(new { success = false, message = "Kullanıcı adı veya parola hatalı." });

            var result = outcome.Auth!;
            return Ok(new
            {
                success = true,
                token = result.Token,
                expiresAt = result.ExpiresAt,
                refreshToken = result.RefreshToken,
                refreshExpiresAt = result.RefreshExpiresAt,
                user = result.User
            });
        }

        // ─── Faz 0 ───
        [HttpPost("refresh")]
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Refresh([FromBody] RefreshTokenCommand command)
        {
            if (command == null || string.IsNullOrWhiteSpace(command.RefreshToken))
                return BadRequest(new { success = false, message = "refreshToken gerekli." });

            var result = await _mediator.Send(command);
            if (result == null)
                return Unauthorized(new { success = false, message = "Oturum süresi doldu. Lütfen tekrar giriş yapın." });

            return Ok(new
            {
                success = true,
                token = result.Token,
                expiresAt = result.ExpiresAt,
                refreshToken = result.RefreshToken,
                refreshExpiresAt = result.RefreshExpiresAt,
                user = result.User
            });
        }

        // ─── Faz 0 ───
        [HttpPost("logout")]
        [AllowAnonymous]
        public async Task<IActionResult> Logout([FromBody] LogoutCommand command)
        {
            await _mediator.Send(command ?? new LogoutCommand());
            return Ok(new { success = true });
        }

        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> Me()
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized(new { success = false, message = "Token geçersiz." });

            var user = await _mediator.Send(new GetMeQuery(userId.Value));
            if (user == null)
                return Unauthorized(new { success = false, message = "Kullanıcı bulunamadı veya pasif." });

            return Ok(new { success = true, user });
        }

        // ─── Faz 0 ───
        [HttpPost("change-password")]
        [Authorize]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest body)
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized(new { success = false, message = "Token geçersiz." });

            if (body == null)
                return BadRequest(new { success = false, message = "Body gerekli." });

            var result = await _mediator.Send(new ChangePasswordCommand
            {
                UserId = userId.Value,
                CurrentPassword = body.CurrentPassword ?? string.Empty,
                NewPassword = body.NewPassword ?? string.Empty
            });

            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            var auth = result.Auth!;
            return Ok(new
            {
                success = true,
                message = result.Message,
                token = auth.Token,
                expiresAt = auth.ExpiresAt,
                refreshToken = auth.RefreshToken,
                refreshExpiresAt = auth.RefreshExpiresAt,
                user = auth.User
            });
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

        private Guid? GetUserId()
        {
            var sub = User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)
                      ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(sub, out var id) ? id : null;
        }

        public class ChangePasswordRequest
        {
            public string? CurrentPassword { get; set; }
            public string? NewPassword { get; set; }
        }
    }
}
