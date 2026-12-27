namespace Warehouse.Contracts.Application;

/// <summary>
/// Сервис аутентификации пользователей
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Выполнить вход по логину и паролю
    /// </summary>
    /// <param name="login">Логин</param>
    /// <param name="password">Пароль</param>
    /// <returns>JWT-токен</returns>
    /// <exception cref="Warehouse.Contracts.Exceptions.UserException">Неверный логин или пароль</exception>
    Task<string> Login(string login, string password);

    /// <summary>
    /// Создать первого пользователя (администратора), если в системе нет ни одного пользователя
    /// </summary>
    /// <param name="login">Логин администратора</param>
    /// <param name="password">Пароль администратора (будет захэширован)</param>
    Task SeedAdmin(string login, string password);

    /// <summary>
    /// Зарегистрировать нового пользователя, создать ему первый склад («Мой склад»)
    /// и вернуть JWT-токен (автовход после регистрации)
    /// </summary>
    /// <param name="login">Логин нового пользователя</param>
    /// <param name="password">Пароль нового пользователя (будет захэширован)</param>
    /// <returns>JWT-токен</returns>
    /// <exception cref="Warehouse.Contracts.Exceptions.UserException">Логин уже занят</exception>
    Task<string> Register(string login, string password);

    /// <summary>
    /// Проверить подпись портала: HMAC-SHA256 от внешнего идентификатора гостя,
    /// ключ — Auth:SigningSecret (env Auth__SigningSecret). Пустой секрет — проверка не пройдена.
    /// </summary>
    /// <param name="externalUserId">Идентификатор гостя из заголовка X-Auth-User-Id</param>
    /// <param name="signature">Подпись из заголовка X-Auth-Signature (hex)</param>
    /// <returns>true, если подпись верна</returns>
    bool VerifyPortalSignature(string? externalUserId, string? signature);

    /// <summary>
    /// Найти или создать локального пользователя портала по внешнему идентификатору.
    /// Новому пользователю создаются склад «Демо-склад» и демо-данные.
    /// </summary>
    /// <param name="externalUserId">Идентификатор гостя из заголовка X-Auth-User-Id</param>
    /// <param name="name">Имя гостя (X-Auth-User-Name)</param>
    /// <param name="email">Email гостя (X-Auth-User-Email) — используется как логин</param>
    /// <returns>Локальный пользователь</returns>
    Task<Warehouse.Domain.Models.UserEntity> ProvisionPortalUserAsync(string externalUserId, string? name, string? email);

    /// <summary>
    /// Вход гостя портала: проверить подпись, найти/создать пользователя и выдать локальный JWT
    /// </summary>
    /// <param name="externalUserId">Идентификатор гостя из заголовка X-Auth-User-Id</param>
    /// <param name="name">Имя гостя</param>
    /// <param name="email">Email гостя</param>
    /// <param name="signature">Подпись из заголовка X-Auth-Signature</param>
    /// <returns>JWT-токен локального пользователя</returns>
    /// <exception cref="Warehouse.Contracts.Exceptions.UserException">Неверная подпись или портал не настроен</exception>
    Task<string> PortalLogin(string? externalUserId, string? name, string? email, string? signature);
}
