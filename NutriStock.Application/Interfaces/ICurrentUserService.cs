namespace NutriStock.Application.Interfaces;

/// <summary>
/// Faz 0 — who is making this request?
///
/// Implemented in the WebAPI layer from the validated JWT (HttpContext.User).
/// Handlers and the DbContext use it to stamp audit fields; outside an HTTP
/// request (seeding, background jobs) every member returns null/false.
/// </summary>
public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Username { get; }
    string? Role { get; }
    bool IsAdmin { get; }

    /// <summary>Faz 1 (Sprint 1D) — istek IP'si; HTTP bağlamı dışında null.</summary>
    string? IpAddress { get; }
}
