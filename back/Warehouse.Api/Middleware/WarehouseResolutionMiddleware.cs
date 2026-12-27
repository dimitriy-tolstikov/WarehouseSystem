using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Warehouse.Contracts.Api.Response;
using Warehouse.Contracts.Application;
using Warehouse.Contracts.Infrastructure;
using Warehouse.Infrastructure.Db;

namespace Warehouse.Api.Middleware;

/// <summary>
/// Стоит между аутентификацией и авторизацией и делает две вещи:
/// 1) Если JWT нет, но пришли подлинные portal-заголовки (X-Auth-* от Traefik sso,
///    подпись сверена с Auth:SigningSecret), находит/создаёт локального пользователя
///    гостя (новому — склад с демо-данными) и подставляет его в HttpContext.User,
///    чтобы сработала обычная [Authorize]-авторизация. Без настроенного секрета
///    или без заголовков — прежнее поведение (только локальный JWT).
/// 2) Определяет текущий склад пользователя и кладёт его в scoped IWarehouseScope,
///    по которому репозитории фильтруют запросы. Склад — из заголовка X-Warehouse-Id
///    (обязательно принадлежит пользователю, иначе 404) либо первый собственный склад.
///    Дальше от клиента WarehouseId не принимается: сервер проставляет его сам.
/// </summary>
public class WarehouseResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public WarehouseResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        // Эти пути живут на собственной аутентификации (логин/регистрация — анонимные,
        // picker провайдеров — сервисный токен): portal-заголовки там не требуются и не блокируют
        var portalExempt = path.StartsWith("/health", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/Auth/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/service/", StringComparison.OrdinalIgnoreCase);

        if (context.User.Identity?.IsAuthenticated != true && !portalExempt)
        {
            var externalUserId = context.Request.Headers["X-Auth-User-Id"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(externalUserId))
            {
                var authService = context.RequestServices.GetRequiredService<IAuthService>();
                var signature = context.Request.Headers["X-Auth-Signature"].FirstOrDefault();
                if (!authService.VerifyPortalSignature(externalUserId, signature))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(new ErrorResponseDto("Ошибка. Неверная подпись портала."));
                    return;
                }

                var user = await authService.ProvisionPortalUserAsync(
                    externalUserId,
                    context.Request.Headers["X-Auth-User-Name"].FirstOrDefault(),
                    context.Request.Headers["X-Auth-User-Email"].FirstOrDefault());

                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim("sub", user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.Login)
                }, "Portal"));
            }
        }

        var userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue("sub");
        if (context.User.Identity?.IsAuthenticated == true && long.TryParse(userIdClaim, out var userId))
        {
            var scope = context.RequestServices.GetRequiredService<IWarehouseScope>();
            scope.UserId = userId;

            var db = context.RequestServices.GetRequiredService<PostgresDbContext>();
            var headerWarehouseId = context.Request.Headers["X-Warehouse-Id"].FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(headerWarehouseId))
            {
                if (!long.TryParse(headerWarehouseId, out var warehouseId))
                {
                    await WriteNotFoundAsync(context);
                    return;
                }

                var owned = await db.Warehouses.AsNoTracking()
                    .AnyAsync(x => x.Id == warehouseId && x.OwnerUserId == userId);
                if (!owned)
                {
                    await WriteNotFoundAsync(context);
                    return;
                }

                scope.WarehouseId = warehouseId;
            }
            else
            {
                scope.WarehouseId = await db.Warehouses.AsNoTracking()
                    .Where(x => x.OwnerUserId == userId)
                    .OrderBy(x => x.Id)
                    .Select(x => (long?)x.Id)
                    .FirstOrDefaultAsync();
            }
        }

        await _next(context);
    }

    private static async Task WriteNotFoundAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new ErrorResponseDto("Ошибка. Склад не найден."));
    }
}
