using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.DTOs;
using NutriStock.Application.Interfaces;
using NutriStock.Domain.Entities;

namespace NutriStock.Application.Auth.Commands;

/// <summary>
/// Sprint 5D — admin-only: register a new user account.
/// The controller checks role from JWT before forwarding; the handler also
/// defends by refusing duplicate usernames so a race can't create two.
/// </summary>
public class RegisterCommand : IRequest<RegisterResult>
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "Staff";
}

public class RegisterResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public UserSummaryDto? User { get; set; }
}

public class RegisterCommandHandler : IRequestHandler<RegisterCommand, RegisterResult>
{
    private readonly IApplicationDbContext _db;

    public RegisterCommandHandler(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<RegisterResult> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var username = (request.Username ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(username))
            return new RegisterResult { Success = false, Message = "Kullanıcı adı zorunlu." };

        // Faz 1: parola politikası change-password ile hizalandı (min 8).
        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
            return new RegisterResult { Success = false, Message = "Parola en az 8 karakter olmalı." };

        // Faz 1: dört rollü model — bilinmeyen rol adı reddedilir (sessizce
        // Staff'a düşürmek bir Viewer'ı yanlışlıkla yetkilendirebilirdi).
        var role = NutriStock.Domain.Enums.UserRoles.Normalize(request.Role);
        if (role == null)
            return new RegisterResult { Success = false, Message = "Geçersiz rol. Geçerli değerler: Admin, Manager, Staff, Viewer." };

        var exists = await _db.Users
            .AnyAsync(u => u.Username.ToLower() == username.ToLower(), cancellationToken);
        if (exists)
            return new RegisterResult { Success = false, Message = "Bu kullanıcı adı zaten kayıtlı." };

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            FullName = string.IsNullOrWhiteSpace(request.FullName) ? username : request.FullName.Trim(),
            Role = role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        return new RegisterResult
        {
            Success = true,
            Message = "Kullanıcı oluşturuldu.",
            User = new UserSummaryDto
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role
            }
        };
    }
}
