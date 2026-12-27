using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Api.Authorization;
using Warehouse.Application.Services;
using Warehouse.Contracts.Api.Response.Dtos;

namespace Warehouse.Api.Controllers.Service;

/// <summary>
/// Сервисный picker отгрузок для провайдеров портала (CRM и др.).
/// Доступ — только по X-Service-Token (см. <see cref="ServiceTokenAuthorizeAttribute"/>),
/// JWT для этого эндпоинта не требуется и его не заменяет.
/// </summary>
[ApiController]
[Route("api/service/shipments")]
[AllowAnonymous]
[ServiceTokenAuthorize]
public class ServiceShipmentsController : ControllerBase
{
    private readonly ShipmentService _shipmentService;

    public ServiceShipmentsController(ShipmentService shipmentService)
    {
        _shipmentService = shipmentService;
    }

    /// <summary>
    /// GET /api/service/shipments/picker?q=&amp;status=&amp;limit=&amp;offset=
    /// → {"items":[{"id","label","sublabel","status"}], "total":N}
    /// </summary>
    [HttpGet("picker")]
    public async Task<ActionResult<PickerResultDto>> Picker(
        string? q = null, string? status = null, int limit = 50, int offset = 0, long? warehouseId = null)
    {
        // warehouseId ограничивает выборку одним складом; без него — legacy-поведение по всем складам
        var result = await _shipmentService.GetPickerAsync(q, status, limit, offset, warehouseId);
        return Ok(new PickerResultDto { Items = result.Items, Total = result.TotalCount });
    }
}
