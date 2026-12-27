using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Warehouse.Contracts.Application;
using Warehouse.Contracts.Exceptions;

namespace Warehouse.Application.Services;

/// <summary>
/// Проверка оплаты счёта в billing: GET {Billing:BaseUrl}/api/invoices/{invoiceId}/status
/// с заголовком X-Service-Token. Таймаут ~3 сек, fail-closed при любой ошибке.
/// Конфигурация: Billing:BaseUrl, Billing:ServiceToken
/// (в проде — env Billing__BaseUrl / Billing__ServiceToken).
/// </summary>
public class BillingGate : IBillingGate
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string? _baseUrl;
    private readonly string? _serviceToken;

    public BillingGate(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _baseUrl = configuration["Billing:BaseUrl"];
        _serviceToken = configuration["Billing:ServiceToken"];
    }

    /// <summary>
    /// Конструктор для тестов/ручной сборки без IConfiguration
    /// </summary>
    public BillingGate(IHttpClientFactory httpClientFactory, string? baseUrl, string? serviceToken)
    {
        _httpClientFactory = httpClientFactory;
        _baseUrl = baseUrl;
        _serviceToken = serviceToken;
    }

    public async Task EnsureInvoicePaidAsync(string? invoiceId, string? expectedSource = null, string? expectedExternalId = null, CancellationToken cancellationToken = default)
    {
        // Legacy-отгрузка без счёта: разрешаем как раньше, в billing не ходим
        if (string.IsNullOrWhiteSpace(invoiceId))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_baseUrl))
        {
            throw Unavailable(invoiceId);
        }

        var url = $"{_baseUrl.TrimEnd('/')}/api/invoices/{Uri.EscapeDataString(invoiceId.Trim())}/status";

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
                throw Unavailable(invoiceId, $"HTTP {(int)response.StatusCode}");
            }

            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token);
            var parsed = Parse(body);
            if (!string.Equals(parsed.Status, "paid", StringComparison.OrdinalIgnoreCase))
            {
                throw new UserException(
                    $"billing gate: invoice not paid (invoiceId={invoiceId.Trim()}). " +
                    "Подписание отгрузки невозможно: счёт не оплачен.");
            }

            // Оплаченный счёт должен быть привязан именно к этому объекту:
            // чужой/непривязанный счёт не подтверждает оплату этой отгрузки.
            if (!string.IsNullOrWhiteSpace(expectedSource) || !string.IsNullOrWhiteSpace(expectedExternalId))
            {
                var bound = !string.IsNullOrWhiteSpace(parsed.ObjectSource)
                    && !string.IsNullOrWhiteSpace(parsed.ObjectExternalId)
                    && string.Equals(parsed.ObjectSource, expectedSource?.Trim(), StringComparison.OrdinalIgnoreCase)
                    && string.Equals(parsed.ObjectExternalId, expectedExternalId?.Trim(), StringComparison.Ordinal);
                if (!bound)
                {
                    throw new UserException(
                        $"billing gate: invoice is not bound to this shipment (invoiceId={invoiceId.Trim()}). " +
                        "Подписание отгрузки невозможно: счёт привязан к другому объекту или не привязан.");
                }
            }
        }
        catch (UserException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException
                                       or JsonException or InvalidOperationException or UriFormatException)
        {
            throw Unavailable(invoiceId, ex.Message);
        }
    }

    private sealed record InvoiceStatus(string? Status, string? ObjectSource, string? ObjectExternalId);

    private static InvoiceStatus Parse(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return new InvoiceStatus(null, null, null);
        }

        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            return new InvoiceStatus(null, null, null);
        }

        string? status = null, objectSource = null, objectExternalId = null;
        foreach (var property in doc.RootElement.EnumerateObject())
        {
            // object_external_id может прийти числом — читаем и строкой, и числом
            var value = property.Value.ValueKind == JsonValueKind.String
                ? property.Value.GetString()
                : property.Value.ValueKind == JsonValueKind.Number
                    ? property.Value.GetRawText()
                    : null;
            if (value is null)
            {
                continue;
            }

            if (string.Equals(property.Name, "status", StringComparison.OrdinalIgnoreCase))
            {
                status = value;
            }
            else if (string.Equals(property.Name, "object_source", StringComparison.OrdinalIgnoreCase))
            {
                objectSource = value;
            }
            else if (string.Equals(property.Name, "object_external_id", StringComparison.OrdinalIgnoreCase))
            {
                objectExternalId = value;
            }
        }

        return new InvoiceStatus(status, objectSource, objectExternalId);
    }

    private static UserException Unavailable(string invoiceId, string? detail = null)
        => new UserException(
            $"billing gate: invoice not paid/unavailable (invoiceId={invoiceId.Trim()}). " +
            "Подписание отгрузки невозможно: статус оплаты счёта не подтверждён." +
            (string.IsNullOrWhiteSpace(detail) ? string.Empty : $" ({detail})"));
}
