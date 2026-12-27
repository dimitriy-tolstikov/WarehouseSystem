using Warehouse.Domain.Models.Base;

namespace Warehouse.Domain.Models;

/// <summary>
/// Пользователь системы
/// </summary>
public class UserEntity : BaseEntityWithId
{
    /// <summary>
    /// Логин пользователя (уникальный)
    /// </summary>
    public string Login { get; set; } = string.Empty;

    /// <summary>
    /// Хэш пароля (BCrypt)
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// Внешний идентификатор пользователя портала (guest UUID из X-Auth-User-Id).
    /// Null у локальных пользователей; у портальных учётка создаётся автоматически
    /// при первом визите вместе со складом и демо-данными.
    /// </summary>
    public string? ExternalId { get; set; }
}
