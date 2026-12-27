using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Warehouse.Contracts.Application;
using Warehouse.Contracts.Exceptions;
using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;

namespace Warehouse.Application.Services;

/// <summary>
/// Сервис аутентификации: проверка логина/пароля (BCrypt) и выдача JWT-токена
/// </summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IWarehouseRepository? _warehouseRepository;
    private readonly IDemoDataSeeder? _demoDataSeeder;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;

    /// <summary>
    /// Конструктор
    /// </summary>
    /// <param name="userRepository"></param>
    /// <param name="configuration"></param>
    public AuthService(IUserRepository userRepository, IConfiguration configuration, ILogger<AuthService>? logger = null, IWarehouseRepository? warehouseRepository = null, IDemoDataSeeder? demoDataSeeder = null)
    {
        _userRepository = userRepository;
        _configuration = configuration;
        _logger = logger ?? NullLogger<AuthService>.Instance;
        _warehouseRepository = warehouseRepository;
        _demoDataSeeder = demoDataSeeder;
    }

    /// <inheritdoc />
    public async Task<string> Login(string login, string password)
    {
        var user = await _userRepository.GetByLogin(login);
        if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
        {
            //Без логина: вход мог быть произвольным, не плодим записи с пользовательским вводом
            _logger.LogWarning("LoginFailed");
            throw new UserException("Неверный логин или пароль");
        }

        _logger.LogInformation("LoginSucceeded {UserId}", user.Id);
        return GenerateToken(user);
    }

    /// <inheritdoc />
    public async Task SeedAdmin(string login, string password)
    {
        if (await _userRepository.HasAnyUser())
        {
            // Администратор уже создан (возможно, до появления складов) — гарантируем ему склад
            var existing = await _userRepository.GetByLogin(login);
            if (existing != null)
            {
                await EnsureDefaultWarehouseAsync(existing);
            }
            return;
        }

        var user = new UserEntity
        {
            Login = login,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password)
        };
        await _userRepository.Add(user);
        await EnsureDefaultWarehouseAsync(user);
    }

    /// <inheritdoc />
    public async Task<string> Register(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            throw new UserException("Не указан логин или пароль");
        }

        if (await _userRepository.GetByLogin(login) != null)
        {
            throw new UserException("Пользователь с таким логином уже существует");
        }

        var user = new UserEntity
        {
            Login = login,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password)
        };
        await _userRepository.Add(user);
        await EnsureDefaultWarehouseAsync(user);
        _logger.LogInformation("UserRegistered {UserId}", user.Id);
        return GenerateToken(user);
    }

    /// <summary>
    /// Создать пользователю первый склад, если у него ещё нет ни одного
    /// </summary>
    private async Task EnsureDefaultWarehouseAsync(UserEntity user)
    {
        if (_warehouseRepository == null)
        {
            return;
        }

        if (!await _warehouseRepository.HasWarehouseForUserAsync(user.Id))
        {
            await _warehouseRepository.EditItem(new WarehouseEntity
            {
                Name = "Мой склад",
                OwnerUserId = user.Id
            });
        }
    }

    /// <inheritdoc />
    public bool VerifyPortalSignature(string? externalUserId, string? signature)
    {
        var secret = _configuration["Auth:SigningSecret"];
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(externalUserId) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        // Портал подписывает только идентификатор гостя: HMAC-SHA256, hex lowercase (см. portal auth /authz)
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(externalUserId.Trim()))).ToLowerInvariant();
        var provided = signature.Trim().ToLowerInvariant();
        return provided.Length == expected.Length
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided));
    }

    /// <inheritdoc />
    public async Task<UserEntity> ProvisionPortalUserAsync(string externalUserId, string? name, string? email)
    {
        var existing = await _userRepository.GetByExternalId(externalUserId);
        if (existing != null)
        {
            return existing;
        }

        var shortId = externalUserId.Replace("-", string.Empty);
        if (shortId.Length > 8) shortId = shortId[..8];
        var login = (email ?? string.Empty).Trim();
        if (login.Length == 0)
        {
            login = $"guest-{shortId}";
        }
        if (login.Length > 200) login = login[..200];
        if (await _userRepository.GetByLogin(login) != null)
        {
            login = $"{login[..Math.Min(login.Length, 180)]}-{shortId}";
        }

        var user = new UserEntity
        {
            Login = login,
            // Пароль локальной учётки гостя не используется (вход только по подписи портала) — случайный и никому не известен
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(32))),
            ExternalId = externalUserId
        };

        try
        {
            await _userRepository.Add(user);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException)
        {
            // Гонка двух первых запросов гостя: учётку уже создал параллельный запрос
            var raced = await _userRepository.GetByExternalId(externalUserId);
            if (raced == null)
            {
                throw;
            }
            return raced;
        }

        // Новый пользователь портала сразу получает склад с демо-данными
        if (_warehouseRepository != null && !await _warehouseRepository.HasWarehouseForUserAsync(user.Id))
        {
            var warehouseId = await _warehouseRepository.EditItem(new WarehouseEntity
            {
                Name = "Демо-склад",
                OwnerUserId = user.Id
            });
            if (_demoDataSeeder != null)
            {
                await _demoDataSeeder.SeedDemoWarehouseAsync(warehouseId);
            }
        }

        _logger.LogInformation("PortalGuestProvisioned {UserId}", user.Id);
        return user;
    }

    /// <inheritdoc />
    public async Task<string> PortalLogin(string? externalUserId, string? name, string? email, string? signature)
    {
        if (!VerifyPortalSignature(externalUserId, signature))
        {
            _logger.LogWarning("PortalLoginFailed");
            throw new UserException("Неверная подпись портала");
        }

        var user = await ProvisionPortalUserAsync(externalUserId!, name, email);
        return GenerateToken(user);
    }

    /// <summary>
    /// Сгенерировать JWT-токен (HS256) для пользователя
    /// </summary>
    private string GenerateToken(UserEntity user)
    {
        var key = _configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException(
                "Ключ подписи JWT не задан. Укажите 'Jwt:Key' в конфигурации " +
                "или переменную окружения 'Jwt__Key'.");
        }

        var expiresMinutes = double.TryParse(_configuration["Jwt:ExpiresMinutes"], out var minutes)
            ? minutes
            : 60;

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Login)
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiresMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
