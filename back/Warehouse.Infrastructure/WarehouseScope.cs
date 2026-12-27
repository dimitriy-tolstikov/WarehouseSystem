using Warehouse.Contracts.Infrastructure;

namespace Warehouse.Infrastructure;

/// <summary>
/// Scoped контекст текущего пользователя/склада запроса.
/// Значения выставляет WarehouseResolutionMiddleware (Warehouse.Api),
/// репозитории только читают готовый WarehouseId при построении запросов.
/// </summary>
public class WarehouseScope : IWarehouseScope
{
    /// <inheritdoc />
    public long? UserId { get; set; }

    /// <inheritdoc />
    public long? WarehouseId { get; set; }
}
