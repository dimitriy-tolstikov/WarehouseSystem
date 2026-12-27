using Warehouse.Domain.Models;

namespace Warehouse.Contracts.Infrastructure;

/// <summary>
/// Репозиторий складов. Доступ ограничен владельцем: пользователь видит
/// и меняет только свои склады (OwnerUserId == текущий пользователь).
/// </summary>
public interface IWarehouseRepository : IArchiveCrudRepository<WarehouseEntity>
{
    /// <summary>
    /// Есть ли у пользователя хотя бы один собственный склад
    /// </summary>
    Task<bool> HasWarehouseForUserAsync(long userId);
}
