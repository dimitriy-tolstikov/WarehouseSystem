using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;

namespace Warehouse.Tests.TestInfrastructure;

public class TestWarehouseRepository : TestCrudRepository<WarehouseEntity>, IWarehouseRepository
{
    public Task SetArchiveItemState(long id, bool newState)
    {
        _entities[id].IsArchive = newState;
        return Task.CompletedTask;
    }

    public Task<bool> HasWarehouseForUserAsync(long userId)
    {
        return Task.FromResult(_entities.Values.Any(x => x.OwnerUserId == userId));
    }
}
