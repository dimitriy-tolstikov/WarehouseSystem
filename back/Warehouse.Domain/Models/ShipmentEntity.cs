using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Warehouse.Domain.Models.Base;

namespace Warehouse.Domain.Models;

/// <summary>
/// Отгрузка со склада
/// </summary>
public class ShipmentEntity : BaseEntityWithId, IWarehouseScopedEntity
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
    /// Дата отгрузки
    /// </summary>
    [Required(ErrorMessage = "Не указана дата отгрузки.")]
    public DateOnly Date { get; set; }

    /// <summary>
    /// Клиент отгрузки
    /// </summary>
    [Required(ErrorMessage = "Не выбран клиент.")]
    [Range(1, long.MaxValue, ErrorMessage = "Идентификатор клиента должен быть положительным.")]
    public long ClientId { get; set; }

    /// <summary>
    /// Клиент отгрузки
    /// </summary>
    [JsonIgnore]
    public virtual ClientEntity? Client { get; set; }

    /// <summary>
    /// Имя клиента
    /// </summary>
    [NotMapped]
    public string? ClientName { get; set; }

    /// <summary>
    /// Подписана ли отгрузка
    /// </summary>
    public bool IsApprove { get; set; }

    /// <summary>
    /// Идентификатор клиента в CRM (пусто — отгрузка без привязки к CRM)
    /// </summary>
    [MaxLength(64, ErrorMessage = "Идентификатор клиента в CRM не может превышать 64 символов.")]
    public string? CrmClientId { get; set; }

    /// <summary>
    /// Идентификатор счёта в billing (пусто — отгрузка без счёта, гейт оплаты не применяется)
    /// </summary>
    [MaxLength(64, ErrorMessage = "Идентификатор счёта не может превышать 64 символов.")]
    public string? InvoiceId { get; set; }

    /// <summary>
    /// Ресурсы отгрузки
    /// </summary>
    public virtual ICollection<ShipmentItemEntity>? ShipmentItems { get; set; }
}
