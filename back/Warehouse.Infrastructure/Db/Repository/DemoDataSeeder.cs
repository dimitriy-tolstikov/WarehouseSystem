using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;

namespace Warehouse.Infrastructure.Db.Repository;

/// <summary>
/// Создаёт компактный демо-набор на складе гостя портала: единицы измерения,
/// ресурсы, клиенты, остатки, одно поступление и одна подписанная отгрузка
/// с недавними датами — дашборд и гриды сразу показывают живые данные.
/// </summary>
public class DemoDataSeeder : IDemoDataSeeder
{
    private readonly PostgresDbContext _context;

    public DemoDataSeeder(PostgresDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task SeedDemoWarehouseAsync(long warehouseId)
    {
        var unitPc = new UnitEntity { Name = "шт.", WarehouseId = warehouseId };
        var unitKg = new UnitEntity { Name = "кг", WarehouseId = warehouseId };
        _context.Units.AddRange(unitPc, unitKg);

        var keyboard = new ResourceEntity { Name = "Клавиатура Logitech K120", WarehouseId = warehouseId };
        var mouse = new ResourceEntity { Name = "Мышь Logitech M185", WarehouseId = warehouseId };
        var monitor = new ResourceEntity { Name = "Монитор Dell 27\"", WarehouseId = warehouseId };
        _context.Resources.AddRange(keyboard, mouse, monitor);

        var clientAlpha = new ClientEntity { Name = "ООО «Альфа»", Address = "г. Москва, ул. Демо, 1", WarehouseId = warehouseId };
        var clientPetrov = new ClientEntity { Name = "ИП Петров", Address = "г. Казань, ул. Примерная, 5", WarehouseId = warehouseId };
        _context.Clients.AddRange(clientAlpha, clientPetrov);

        await _context.SaveChangesAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        _context.Balances.AddRange(
            new BalanceEntity { WarehouseId = warehouseId, ResourceId = keyboard.Id, UnitId = unitPc.Id, Quantity = 46 },
            new BalanceEntity { WarehouseId = warehouseId, ResourceId = mouse.Id, UnitId = unitPc.Id, Quantity = 115 },
            new BalanceEntity { WarehouseId = warehouseId, ResourceId = monitor.Id, UnitId = unitPc.Id, Quantity = 7 });

        var income = new IncomeEntity
        {
            WarehouseId = warehouseId,
            Number = "Д-1001",
            Date = today.AddDays(-5),
            IncomeItems = new List<IncomeItemEntity>
            {
                new() { ResourceId = keyboard.Id, UnitId = unitPc.Id, Quantity = 50 },
                new() { ResourceId = mouse.Id, UnitId = unitPc.Id, Quantity = 120 },
                new() { ResourceId = monitor.Id, UnitId = unitPc.Id, Quantity = 10 },
            }
        };
        _context.Incomes.Add(income);

        var shipment = new ShipmentEntity
        {
            WarehouseId = warehouseId,
            Number = "О-1001",
            Date = today.AddDays(-1),
            ClientId = clientAlpha.Id,
            IsApprove = true,
            ShipmentItems = new List<ShipmentItemEntity>
            {
                new() { ResourceId = keyboard.Id, UnitId = unitPc.Id, Quantity = 4 },
                new() { ResourceId = mouse.Id, UnitId = unitPc.Id, Quantity = 5 },
                new() { ResourceId = monitor.Id, UnitId = unitPc.Id, Quantity = 3 },
            }
        };
        _context.Shipments.Add(shipment);

        await _context.SaveChangesAsync();
    }
}
