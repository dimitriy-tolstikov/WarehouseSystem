using Warehouse.Contracts.Api.Response;
using Warehouse.Contracts.Api.Response.Dtos;
using Warehouse.Domain.Models;

namespace Warehouse.Contracts.Infrastructure;

/// <summary>
/// Репозиторий для отгрузок
/// </summary>
public interface IShipmentRepository : ICrudRepository<ShipmentEntity>
{
    /// <summary>
    /// Изменение состояния отгрузки, подписана или не подписана
    /// </summary>
    /// <param name="id"></param>
    /// <param name="newStateCode"></param>
    /// <returns></returns>
    public Task ChangeStateAsync(long id, string newStateCode);

    /// <summary>
    /// Picker-выборка отгрузок для сервисного эндпоинта провайдера:
    /// регистронезависимый поиск по номеру/клиенту/адресу, фильтр по состоянию подписи.
    /// </summary>
    /// <param name="warehouseId">Фильтр по складу; null — без фильтра (legacy-вызовы сервисным токеном)</param>
    Task<PagedResult<PickerItemDto>> GetPickerAsync(string? q, string? status, int limit, int offset, long? warehouseId = null);
}
