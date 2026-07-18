using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using NutriStock.Application.Behaviors;

namespace NutriStock.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddAutoMapper(cfg => cfg.AddMaps(Assembly.GetExecutingAssembly()));
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        
        services.AddMediatR(cfg => {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            // Faz 1 (Sprint 1D): audit, validation'dan SONRA (handler'a en
            // yakın) — log yalnız gerçekten yürütülen komutları anlatır.
            cfg.AddOpenBehavior(typeof(AuditBehavior<,>));
        });

        return services;
    }
}
