using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using NutriStock.Application.Interfaces;

namespace NutriStock.WebAPI.Services;

/// <summary>
/// Faz 0 — reads the current login from the validated JWT on the request.
/// Registered scoped; anywhere outside a request (seeding, background jobs)
/// HttpContext is null and every member returns null/false.
/// </summary>
public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _http;

    public CurrentUserService(IHttpContextAccessor http)
    {
        _http = http;
    }

    private ClaimsPrincipal? Principal => _http.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            // "sub" may arrive as-is or mapped to NameIdentifier depending on
            // the inbound claim-type mapping; accept both.
            var sub = Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                      ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(sub, out var id) ? id : null;
        }
    }

    public string? Username =>
        Principal?.FindFirstValue(JwtRegisteredClaimNames.UniqueName)
        ?? Principal?.Identity?.Name;

    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);

    public bool IsAdmin => Principal?.IsInRole("Admin") ?? false;

    // Faz 1 (Sprint 1D) — audit log "nereden" kolonu.
    public string? IpAddress =>
        _http.HttpContext?.Connection?.RemoteIpAddress?.ToString();
}
