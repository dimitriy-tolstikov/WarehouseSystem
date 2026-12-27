using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Application.Services;
using Warehouse.Contracts.Api.Response.Dtos;

namespace Warehouse.Api.Controllers;

/// <summary>
/// Прокси picker-эндпоинтов внешних сервисов (CRM, billing) для UI.
/// Обычная JWT-авторизация пользователя (в отличие от сервисных picker'ов провайдеров).
/// При недоступности upstream — 200 {"items":[],"total":0} (UI деградирует, а не падает).
/// </summary>
[ApiController]
// Без префикса "api/": frontend-nginx срезает его при proxy_pass на backend
// (как у остальных контроллеров с [Route("[controller]")]). Снаружи: /api/integrations/*.
[Route("integrations")]
[Authorize]
public class IntegrationsController : ControllerBase
{
    private readonly IntegrationPickerProxyService _proxyService;

    /// <summary>
    /// Конструктор
    /// </summary>
    /// <param name="proxyService"></param>
    public IntegrationsController(IntegrationPickerProxyService proxyService)
    {
        _proxyService = proxyService;
    }

    /// <summary>
    /// GET /api/integrations/crm-clients?q= → {Crm__BaseUrl}/api/clients/picker
    /// </summary>
    [HttpGet("crm-clients")]
    public async Task<ActionResult<PickerResultDto>> CrmClients(string? q = null)
        => Ok(await _proxyService.GetCrmClientsAsync(q));

    /// <summary>
    /// GET /api/integrations/billing-invoices?q=&amp;status= → {Billing__BaseUrl}/api/service/invoices/picker
    /// </summary>
    [HttpGet("billing-invoices")]
    public async Task<ActionResult<PickerResultDto>> BillingInvoices(string? q = null, string? status = null)
        => Ok(await _proxyService.GetBillingInvoicesAsync(q, status));
}
