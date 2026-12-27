namespace Warehouse.Contracts.Infrastructure;

/// <summary>
/// Наполняет новый склад гостя портала демо-данными (единицы, ресурсы, клиенты,
/// остатки и пара документов), чтобы демо не открывалось пустым.
/// </summary>
public interface IDemoDataSeeder
{
    /// <summary>
    /// Создать демо-данные на уже существующем складе
    /// </summary>
    /// <param name="warehouseId">Идентификатор склада</param>
    Task SeedDemoWarehouseAsync(long warehouseId);
}
