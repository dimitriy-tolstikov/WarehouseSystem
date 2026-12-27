using Warehouse.Contracts.Infrastructure;

namespace Warehouse.Tests.TestInfrastructure;

public class TestDemoDataSeeder : IDemoDataSeeder
{
    public List<long> SeededWarehouseIds { get; } = new();

    public Task SeedDemoWarehouseAsync(long warehouseId)
    {
        SeededWarehouseIds.Add(warehouseId);
        return Task.CompletedTask;
    }
}
