using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Warehouse.Contracts.Api.Response.Dtos;

namespace Warehouse.Application.Services;

/// <summary>
/// Прокси picker-эндпоинтов CRM/billing для UI warehouse (обычная JWT-авторизация —
/// на контроллере). Вызовы вверх — с X-Service-Token (Billing:ServiceToken), как IBillingGate.
/// Конфигурация: Crm:BaseUrl (env Crm__BaseUrl), Billing:BaseUrl (env Billing__BaseUrl).
/// Деградация вместо краша: пустой BaseUrl / ошибка upstream / битый JSON →
/// лог-предупреждение и пустой результат {"items":[],"total":0}.
/// </summary>
public class IntegrationPickerProxyService
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string? _crmBaseUrl;
    private readonly string? _billingBaseUrl;
    private readonly string? _serviceToken;
    private readonly ILogger<IntegrationPickerProxyService> _logger;

    public IntegrationPickerProxyService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<IntegrationPickerProxyService>? logger = null)
    {
        _httpClientFactory = httpClientFactory;
        _crmBaseUrl = configuration["Crm:BaseUrl"];
        _billingBaseUrl = configuration["Billing:BaseUrl"];
        _serviceToken = FirstNonEmpty(
            configuration["Billing:ServiceToken"],
            configuration["BILLING_SERVICE_TOKEN"],
            configuration["PORTAL_SERVICE_TOKEN"]);
        _logger = logger ?? NullLogger<IntegrationPickerProxyService>.Instance;
    }

    /// <summary>Конструктор для тестов/ручной сборки без IConfiguration</summary>
    public IntegrationPickerProxyService(
        IHttpClientFactory httpClientFactory,
        string? crmBaseUrl,
        string? billingBaseUrl,
        string? serviceToken,
        ILogger<IntegrationPickerProxyService>? logger = null)
    {
        _httpClientFactory = httpClientFactory;
        _crmBaseUrl = crmBaseUrl;
        _billingBaseUrl = billingBaseUrl;
        _serviceToken = serviceToken;
        _logger = logger ?? NullLogger<IntegrationPickerProxyService>.Instance;
    }

    /// <summary>GET {Crm:BaseUrl}/api/clients/picker?q=</summary>
    public Task<PickerResultDto> GetCrmClientsAsync(string? q, CancellationToken cancellationToken = default)
        => FetchAsync(_crmBaseUrl, "/api/clients/picker", q, null, "crm clients picker", cancellationToken);

    /// <summary>GET {Billing:BaseUrl}/api/service/invoices/picker?q=&amp;status=</summary>
    public Task<PickerResultDto> GetBillingInvoicesAsync(string? q, string? status, CancellationToken cancellationToken = default)
        => FetchAsync(_billingBaseUrl, "/api/service/invoices/picker", q, status, "billing invoices picker", cancellationToken);

    private async Task<PickerResultDto> FetchAsync(
        string? baseUrl, string path, string? q, string? status, string label, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            _logger.LogWarning("Integrations proxy: {Label} is not configured (empty base URL)", label);
            return PickerResultDto.Empty;
        }

        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(q))
        {
            query.Add($"q={Uri.EscapeDataString(q.Trim())}");
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            query.Add($"status={Uri.EscapeDataString(status.Trim())}");
        }
        var url = $"{baseUrl.TrimEnd('/')}{path}" + (query.Count > 0 ? "?" + string.Join("&", query) : string.Empty);

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(Timeout);

            var client = _httpClientFactory.CreateClient();
            client.Timeout = Timeout;

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrWhiteSpace(_serviceToken))
            {
                request.Headers.TryAddWithoutValidation("X-Service-Token", _serviceToken.Trim());
            }

            using var response = await client.SendAsync(request, timeoutCts.Token);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogWarning("Integrations proxy: {Label} returned HTTP {StatusCode} ({Url})", label, (int)response.StatusCode, url);
                return PickerResultDto.Empty;
            }

            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token);
            return Parse(body, label);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException
                                       or JsonException or InvalidOperationException or UriFormatException)
        {
            _logger.LogWarning(ex, "Integrations proxy: {Label} call failed ({Url})", label, url);
            return PickerResultDto.Empty;
        }
    }

    private PickerResultDto Parse(string body, string label)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            JsonElement itemsElement;
            long? total = null;
            if (root.ValueKind == JsonValueKind.Array)
            {
                itemsElement = root;
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                if (!TryGetProperty(root, "items", out itemsElement) || itemsElement.ValueKind != JsonValueKind.Array)
                {
                    _logger.LogWarning("Integrations proxy: {Label} response has no items array", label);
                    return PickerResultDto.Empty;
                }
                if (TryGetProperty(root, "total", out var totalElement)
                    && totalElement.ValueKind == JsonValueKind.Number
                    && totalElement.TryGetInt64(out var parsedTotal))
                {
                    total = parsedTotal;
                }
            }
            else
            {
                _logger.LogWarning("Integrations proxy: {Label} response is not an object/array", label);
                return PickerResultDto.Empty;
            }

            var items = new List<PickerItemDto>();
            foreach (var element in itemsElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }
                var id = GetString(element, "id");
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }
                items.Add(new PickerItemDto
                {
                    Id = id,
                    Label = FirstNonEmpty(GetString(element, "label"), GetString(element, "title"),
                        GetString(element, "name"), id) ?? id,
                    Sublabel = GetString(element, "sublabel"),
                    Status = GetString(element, "status"),
                    Amount = GetString(element, "amount"),
                    Client = GetString(element, "client")
                });
            }

            return new PickerResultDto { Items = items, Total = total ?? items.Count };
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Integrations proxy: {Label} response is not valid JSON", label);
            return PickerResultDto.Empty;
        }
    }

    private static bool TryGetProperty(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var property in obj.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    /// <summary>Строка или число → текст; объект/массив/отсутствует → null</summary>
    private static string? GetString(JsonElement obj, string name)
    {
        if (!TryGetProperty(obj, name, out var value))
        {
            return null;
        }
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
