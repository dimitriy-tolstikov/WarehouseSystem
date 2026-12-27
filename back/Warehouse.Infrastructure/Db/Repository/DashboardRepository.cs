using Microsoft.EntityFrameworkCore;
using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;

namespace Warehouse.Infrastructure.Db.Repository;

/// <summary>
/// Репозиторий для агрегирующих запросов дашборда
/// </summary>
public class DashboardRepository : IDashboardRepository
{
    /// <summary>
    /// Контект БД
    /// </summary>
    protected PostgresDbContext DB { get; private set; }

    /// <summary>
    /// Конструктор класса
    /// </summary>
    private readonly IWarehouseScope? _scope;

    public DashboardRepository(PostgresDbContext db, IWarehouseScope? scope = null)
    {
        DB = db ?? throw new ArgumentNullException(nameof(db));
        _scope = scope;
    }

    private bool ScopeActive => _scope != null && (_scope.UserId != null || _scope.WarehouseId != null);
    private long ScopedWarehouseId => _scope?.WarehouseId ?? -1;

    /// <inheritdoc/>
    public IQueryable<BalanceEntity> Balances => ScopeActive ? DB.Balances.AsNoTracking().Where(x => x.WarehouseId == ScopedWarehouseId) : DB.Balances.AsNoTracking();

    /// <inheritdoc/>
    public IQueryable<IncomeEntity> Incomes => ScopeActive ? DB.Incomes.AsNoTracking().Where(x => x.WarehouseId == ScopedWarehouseId) : DB.Incomes.AsNoTracking();

    /// <inheritdoc/>
    public IQueryable<IncomeItemEntity> IncomeItems => ScopeActive ? DB.IncomeItems.AsNoTracking().Where(x => x.Income != null && x.Income.WarehouseId == ScopedWarehouseId) : DB.IncomeItems.AsNoTracking();

    /// <inheritdoc/>
    public IQueryable<ShipmentEntity> Shipments => ScopeActive ? DB.Shipments.AsNoTracking().Where(x => x.WarehouseId == ScopedWarehouseId) : DB.Shipments.AsNoTracking();

    /// <inheritdoc/>
    public IQueryable<ShipmentItemEntity> ShipmentItems => ScopeActive ? DB.ShipmentItems.AsNoTracking().Where(x => x.Shipment != null && x.Shipment.WarehouseId == ScopedWarehouseId) : DB.ShipmentItems.AsNoTracking();

    /// <inheritdoc/>
    public IQueryable<ClientEntity> Clients => ScopeActive ? DB.Clients.AsNoTracking().Where(x => x.WarehouseId == ScopedWarehouseId) : DB.Clients.AsNoTracking();
}
