namespace Warehouse.Domain.Models.Base;

/// <summary>
/// Сущность, принадлежащая конкретному складу (тенанту).
/// WarehouseId выставляется сервером из текущего склада пользователя,
/// клиентскому значению не доверяем.
/// </summary>
public interface IWarehouseScopedEntity
{
    /// <summary>Идентификатор склада-владельца данных</summary>
    long WarehouseId { get; set; }
}
