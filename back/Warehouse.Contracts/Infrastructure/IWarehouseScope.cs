namespace Warehouse.Contracts.Infrastructure;

/// <summary>
/// Текущий контекст пользователя и выбранного им склада на время запроса.
/// Заполняется middleware после аутентификации: UserId — из JWT-claims,
/// WarehouseId — из заголовка X-Warehouse-Id (после проверки владения)
/// либо первого склада пользователя. Репозитории фильтруют все запросы по нему.
/// </summary>
public interface IWarehouseScope
{
    /// <summary>Идентификатор аутентифицированного пользователя (null — нет пользователя, сервисные вызовы)</summary>
    long? UserId { get; set; }

    /// <summary>Идентификатор текущего склада (null — пользователь ещё не создал ни одного склада)</summary>
    long? WarehouseId { get; set; }
}
