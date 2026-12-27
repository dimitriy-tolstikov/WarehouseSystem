using System.Text.Json.Serialization;

namespace Warehouse.Contracts.Api.Response.Dtos;

/// <summary>
/// Элемент picker-списка провайдера (CRM/billing/warehouse) для <c>&lt;select&gt;</c> в UI.
/// Контракт: {"id","label","sublabel","status"}; amount/client — опциональные поля
/// счетов billing (сумма/клиент), пробрасываются прокси в Warehouse.
/// </summary>
public class PickerItemDto
{
    /// <summary>Идентификатор объекта у провайдера (строкой)</summary>
    public required string Id { get; init; }

    /// <summary>Основной текст для отображения</summary>
    public required string Label { get; init; }

    /// <summary>Вспомогательный текст (адрес назначения и т.п.), может отсутствовать</summary>
    public string? Sublabel { get; init; }

    /// <summary>Состояние объекта у провайдера, может отсутствовать</summary>
    public string? Status { get; init; }

    /// <summary>Сумма (для счетов billing), если провайдер её отдаёт</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Amount { get; init; }

    /// <summary>Клиент (для счетов billing), если провайдер его отдаёт</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Client { get; init; }
}

/// <summary>
/// Ответ picker-эндпоинта: {"items":[...], "total":N}
/// </summary>
public class PickerResultDto
{
    /// <summary>Элементы страницы</summary>
    public List<PickerItemDto> Items { get; init; } = new();

    /// <summary>Общее количество подходящих элементов (без пагинации)</summary>
    public long Total { get; init; }

    public static PickerResultDto Empty => new() { Items = new List<PickerItemDto>(), Total = 0 };
}
