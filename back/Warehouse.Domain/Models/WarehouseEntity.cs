using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Warehouse.Domain.Models.Base;

namespace Warehouse.Domain.Models;

/// <summary>
/// Склад — тенант системы. Каждый пользователь видит и меняет только свои склады:
/// ресурсы, клиенты, документы и балансы принадлежат складу через WarehouseId.
/// </summary>
public class WarehouseEntity : BaseEntityWithIdArchiveName
{
    /// <summary>
    /// Владелец склада (пользователь, создавший склад)
    /// </summary>
    [Range(1, long.MaxValue, ErrorMessage = "Идентификатор владельца должен быть положительным.")]
    public long OwnerUserId { get; set; }

    /// <summary>
    /// Владелец склада
    /// </summary>
    [JsonIgnore]
    public virtual UserEntity? Owner { get; set; }
}
