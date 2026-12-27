using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;
using Warehouse.Infrastructure.Db.Repository.Base;

namespace Warehouse.Infrastructure.Db.Repository;

/// <summary>
/// Репозиторий ресурсов: только текущий склад пользователя
/// </summary>
public class ResourceRepository : ArchiveCrudRepository<ResourceEntity>
{
    public ResourceRepository(PostgresDbContext db, IWarehouseScope? scope = null) : base(db, scope) { }

    protected override IQueryable<ResourceEntity> ApplyScope(IQueryable<ResourceEntity> query)
        => ScopeByWarehouse(query, x => x.WarehouseId);
}

/// <summary>
/// Репозиторий единиц измерения: только текущий склад пользователя
/// </summary>
public class UnitRepository : ArchiveCrudRepository<UnitEntity>
{
    public UnitRepository(PostgresDbContext db, IWarehouseScope? scope = null) : base(db, scope) { }

    protected override IQueryable<UnitEntity> ApplyScope(IQueryable<UnitEntity> query)
        => ScopeByWarehouse(query, x => x.WarehouseId);
}

/// <summary>
/// Репозиторий клиентов: только текущий склад пользователя
/// </summary>
public class ClientRepository : ArchiveCrudRepository<ClientEntity>
{
    public ClientRepository(PostgresDbContext db, IWarehouseScope? scope = null) : base(db, scope) { }

    protected override IQueryable<ClientEntity> ApplyScope(IQueryable<ClientEntity> query)
        => ScopeByWarehouse(query, x => x.WarehouseId);
}
