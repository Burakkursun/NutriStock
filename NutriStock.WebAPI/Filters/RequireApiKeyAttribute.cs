using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NutriStock.Application.ApiKeys;
using NutriStock.Application.Interfaces;

namespace NutriStock.WebAPI.Filters
{
    // Faz 4E — Public API uçlarını X-Api-Key başlığıyla korur.
    //   [RequireApiKey]                → read/write anahtar kabul
    //   [RequireApiKey(Scope="write")] → yalnız write kapsamlı anahtar
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
    public class RequireApiKeyAttribute : Attribute, IAsyncActionFilter
    {
        public string Scope { get; set; } = "read";

        public async Task OnActionExecutionAsync(
            ActionExecutingContext ctx, ActionExecutionDelegate next)
        {
            var header = ctx.HttpContext.Request.Headers["X-Api-Key"].ToString();
            var parsed = ApiKeyHasher.Parse(header);
            if (parsed == null)
            {
                ctx.Result = new UnauthorizedObjectResult(new
                { success = false, message = "X-Api-Key başlığı gerekli." });
                return;
            }

            var db = ctx.HttpContext.RequestServices.GetRequiredService<IApplicationDbContext>();
            var key = await db.ApiKeys.FirstOrDefaultAsync(
                k => k.Prefix == parsed.Value.prefix && k.IsActive);

            if (key == null || !ApiKeyHasher.Verify(parsed.Value.secret, key.SecretHash))
            {
                ctx.Result = new UnauthorizedObjectResult(new
                { success = false, message = "Geçersiz veya pasif API anahtarı." });
                return;
            }

            if (Scope == "write" && key.Scope != "write")
            {
                ctx.Result = new ObjectResult(new
                { success = false, message = "Bu işlem için 'write' kapsamlı anahtar gerekir." })
                { StatusCode = 403 };
                return;
            }

            key.LastUsedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(default);

            ctx.HttpContext.Items["ApiKeyScope"] = key.Scope;
            ctx.HttpContext.Items["ApiKeyName"] = key.Name;
            await next();
        }
    }
}
