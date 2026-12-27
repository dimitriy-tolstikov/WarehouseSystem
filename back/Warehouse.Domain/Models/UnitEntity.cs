using System.Text.Json.Serialization;
using Warehouse.Domain.Models.Base;

namespace Warehouse.Domain.Models;

/// <summary>
/// Единица измерения, шт. кг. и тп.
/// </summary>
public class UnitEntity : BaseEntityWithIdArchiveName, IWarehouseScopedEntity
{
    /// <summary>
    /// Склад, которому принадлежит единица измерения (выставляется сервером)
    /// </summary>
    public long WarehouseId { get; set; }

    /// <summary>
    /// Склад, которому принадлежит запись
    /// </summary>
    [JsonIgnore]
    public virtual WarehouseEntity? Warehouse { get; set; }
    /// <summary>
    /// Навигационное свойство поступлений
    /// </summary>
    [JsonIgnore]
    public virtual ICollection<IncomeItemEntity>? IncomeItems { get; set; }

    /// <summary>
    /// Навигационное свойство отгрузок
    /// </summary>
    [JsonIgnore]
    public virtual ICollection<ShipmentItemEntity>? ShipmentItems { get; set; }

    /// <summary>
    /// Навигационное свойство баланса
    /// </summary>
    [JsonIgnore]
    public virtual ICollection<BalanceEntity>? BalanceItems { get; set; }
}
