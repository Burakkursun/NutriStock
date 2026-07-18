using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NutriStock.Application.Interfaces;
using NutriStock.Infrastructure.Auth;
using NutriStock.Infrastructure.Persistence;
using NutriStock.Infrastructure.Services;

namespace NutriStock.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                b => b.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddTransient<IScraperService, PlaywrightScraperService>();

        // ─── Sprint 5D — JWT signing service ───
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        // ─── Sprint 20 — Expo Push API ───
        services.AddSingleton<IExpoPushService, ExpoPushService>();

        return services;
    }
}
