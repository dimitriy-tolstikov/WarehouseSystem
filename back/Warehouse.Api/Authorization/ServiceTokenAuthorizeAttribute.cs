using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Warehouse.Contracts.Api.Response;

namespace Warehouse.Api.Authorization;

/// <summary>
/// Доступ только при верном заголовке X-Service-Token (значение — Billing:ServiceToken,
/// в проде env Billing__ServiceToken; fallback на portal env-ключи
/// BILLING_SERVICE_TOKEN / PORTAL_SERVICE_TOKEN, если основной не задан).
/// Применяется вместе с [AllowAnonymous] на picker-эндпоинте провайдера:
/// JWT не требуется, но и не заменяет сервисный токен.
/// Fail-closed: пустой ожидаемый токен в конфигурации — 503, неверный/отсутствующий — 401.
/// </summary>
public sealed class ServiceTokenAuthorizeAttribute : Attribute, IAuthorizationFilter
{
    public const string HeaderName = "X-Service-Token";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var configuration = context.HttpContext.RequestServices.GetService<IConfiguration>();
        var expected = FirstNonEmpty(
            configuration?["Billing:ServiceToken"],
            configuration?["BILLING_SERVICE_TOKEN"],
            configuration?["PORTAL_SERVICE_TOKEN"]);

        if (string.IsNullOrWhiteSpace(expected))
        {
            context.Result = new ObjectResult(
                new ErrorResponseDto("Service token is not configured.")) { StatusCode = StatusCodes.Status503ServiceUnavailable };
            return;
        }

        context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var providedValues);
        var provided = providedValues.ToString().Trim();

        if (string.IsNullOrWhiteSpace(provided) || !FixedTimeEquals(expected.Trim(), provided))
        {
            context.Result = new ObjectResult(
                new ErrorResponseDto("Unauthorized.")) { StatusCode = StatusCodes.Status401Unauthorized };
        }
    }

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static bool FixedTimeEquals(string expected, string provided)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length
               && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}
