using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Warehouse.Domain.Models.Base;

namespace Warehouse.Domain.Models;

/// <summary>
/// Поступление на склад
/// </summary>
public class IncomeEntity : BaseEntityWithId, IWarehouseScopedEntity
{
    /// <summary>
    /// Склад, которому принадлежит документ (выставляется сервером)
    /// </summary>
    public long WarehouseId { get; set; }

    /// <summary>
    /// Склад, которому принадлежит запись
    /// </summary>
    [JsonIgnore]
    public virtual WarehouseEntity? Warehouse { get; set; }
    /// <summary>
    /// Номер
    /// </summary>
    [Required(ErrorMessage = "Не указан номер документа.")]
    [MaxLength(50, ErrorMessage = "Номер документа не может превышать 50 символов.")]
    public required string Number { get; set; }

    /// <summary>
    /// Дата поступления
    /// </summary>
    [Required(ErrorMessage = "Не указана дата поступления.")]
    public DateOnly Date { get; set; }

    /// <summary>
    /// Ресурсы поступления
    /// </summary>
    public virtual ICollection<IncomeItemEntity>? IncomeItems { get; set; }
}
