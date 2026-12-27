using Microsoft.EntityFrameworkCore;
using Warehouse.Contracts.Exceptions;
using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;
using Warehouse.Infrastructure.Db.Repository.Base;

namespace Warehouse.Infrastructure.Db.Repository;

/// <summary>
/// Репозиторий складов: пользователь видит и меняет только свои склады.
/// Владельца проставляет сервер из текущего пользователя — клиентское
/// значение OwnerUserId в запросе игнорируется.
/// </summary>
public class WarehouseRepository : ArchiveCrudRepository<WarehouseEntity>, IWarehouseRepository
{
    public WarehouseRepository(PostgresDbContext db, IWarehouseScope? scope = null) : base(db, scope) { }

    /// <summary>
    /// Имя уникально в пределах владельца (как уникальный индекс OwnerUserId+Name).
    /// Базовая проверка в ArchiveCrudRepository фильтрует по текущему пользователю,
    /// которой при регистрации/seed ещё нет — проверяем явно по OwnerUserId самого склада.
    /// </summary>
    protected override async Task PreCreateEditCheck(WarehouseEntity item, WarehouseEntity? oldItem)
    {
        var existEntity = await DB.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OwnerUserId == item.OwnerUserId && x.Name == item.Name);
        if (existEntity != null && existEntity.Id != item.Id)
        {
            throw new UserException($"Ошибка создания. Склад с наименованием <{item.Name}> уже есть у этого пользователя.");
        }
    }

    protected override IQueryable<WarehouseEntity> ApplyScope(IQueryable<WarehouseEntity> query)
    {
        // Без аутентифицированного пользователя (регистрация, seed) фильтр не применяется
        return Scope?.UserId == null
            ? query
            : query.Where(x => x.OwnerUserId == Scope.UserId.Value);
    }

    public async Task<bool> HasWarehouseForUserAsync(long userId)
    {
        return await DB.Warehouses.AsNoTracking().AnyAsync(x => x.OwnerUserId == userId);
    }

    public override async Task<long> EditItem(WarehouseEntity item)
    {
        if (Scope?.UserId != null)
        {
            item.OwnerUserId = Scope.UserId.Value;
        }

        return await base.EditItem(item);
    }
}
