using Microsoft.Extensions.Configuration;
using Warehouse.Application.Services;
using Warehouse.Contracts.Exceptions;
using Warehouse.Tests.TestInfrastructure;

namespace Warehouse.Tests.Application;

public class AuthServiceTests
{
    private static AuthService CreateService(TestUserRepository userRepository)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "unit-test-jwt-key-at-least-32-characters-long",
                ["Jwt:Issuer"] = "Warehouse.Api",
                ["Jwt:Audience"] = "Warehouse.Client",
                ["Jwt:ExpiresMinutes"] = "60"
            })
            .Build();
        return new AuthService(userRepository, configuration);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsToken()
    {
        var userRepository = new TestUserRepository();
        var authService = CreateService(userRepository);
        await authService.SeedAdmin("admin", "secret");

        var token = await authService.Login("admin", "secret");

        Assert.False(string.IsNullOrWhiteSpace(token));
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsUserException()
    {
        var userRepository = new TestUserRepository();
        var authService = CreateService(userRepository);
        await authService.SeedAdmin("admin", "secret");

        await Assert.ThrowsAsync<UserException>(() => authService.Login("admin", "wrong"));
    }

    [Fact]
    public async Task Login_UnknownLogin_ThrowsUserException()
    {
        var userRepository = new TestUserRepository();
        var authService = CreateService(userRepository);
        await authService.SeedAdmin("admin", "secret");

        await Assert.ThrowsAsync<UserException>(() => authService.Login("unknown", "secret"));
    }

    [Fact]
    public async Task Register_NewUser_CreatesUserWarehouseAndReturnsToken()
    {
        var userRepository = new TestUserRepository();
        var warehouseRepository = new TestWarehouseRepository();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "unit-test-jwt-key-at-least-32-characters-long",
                ["Jwt:Issuer"] = "Warehouse.Api",
                ["Jwt:Audience"] = "Warehouse.Client",
                ["Jwt:ExpiresMinutes"] = "60"
            })
            .Build();
        var authService = new AuthService(userRepository, configuration, warehouseRepository: warehouseRepository);

        var token = await authService.Register("newuser", "secret");

        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.True(await warehouseRepository.HasWarehouseForUserAsync(1));
    }

    [Fact]
    public async Task Register_DuplicateLogin_ThrowsUserException()
    {
        var userRepository = new TestUserRepository();
        var authService = CreateService(userRepository);
        await authService.SeedAdmin("admin", "secret");

        await Assert.ThrowsAsync<UserException>(() => authService.Register("admin", "other-secret"));
    }

    private static (AuthService Service, TestUserRepository Users, TestWarehouseRepository Warehouses, TestDemoDataSeeder Seeder) CreatePortalService()
    {
        var userRepository = new TestUserRepository();
        var warehouseRepository = new TestWarehouseRepository();
        var seeder = new TestDemoDataSeeder();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "unit-test-jwt-key-at-least-32-characters-long",
                ["Jwt:Issuer"] = "Warehouse.Api",
                ["Jwt:Audience"] = "Warehouse.Client",
                ["Jwt:ExpiresMinutes"] = "60",
                ["Auth:SigningSecret"] = "portal-secret"
            })
            .Build();
        var service = new AuthService(userRepository, configuration, warehouseRepository: warehouseRepository, demoDataSeeder: seeder);
        return (service, userRepository, warehouseRepository, seeder);
    }

    private static string Sign(string externalId)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes("portal-secret"));
        return Convert.ToHexString(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(externalId))).ToLowerInvariant();
    }

    [Fact]
    public async Task PortalLogin_NewGuest_CreatesUserWarehouseWithDemoDataAndReturnsToken()
    {
        var (service, users, warehouses, seeder) = CreatePortalService();
        var externalId = Guid.NewGuid().ToString();

        var token = await service.PortalLogin(externalId, "guest-1234", "guest-1234@guest.dev", Sign(externalId));

        Assert.False(string.IsNullOrWhiteSpace(token));
        var user = await users.GetByExternalId(externalId);
        Assert.NotNull(user);
        Assert.Equal("guest-1234@guest.dev", user.Login);
        Assert.True(await warehouses.HasWarehouseForUserAsync(user.Id));
        Assert.Single(seeder.SeededWarehouseIds);

        // Повторный вход того же гостя: тот же пользователь, склад и демо-данные не плодятся
        var token2 = await service.PortalLogin(externalId, "guest-1234", "guest-1234@guest.dev", Sign(externalId));
        Assert.False(string.IsNullOrWhiteSpace(token2));
        Assert.Single(seeder.SeededWarehouseIds);
    }

    [Fact]
    public async Task PortalLogin_BadSignature_ThrowsUserException()
    {
        var (service, users, _, _) = CreatePortalService();
        var externalId = Guid.NewGuid().ToString();

        await Assert.ThrowsAsync<UserException>(() =>
            service.PortalLogin(externalId, "guest-1234", "guest-1234@guest.dev", new string('0', 64)));
        Assert.Null(await users.GetByExternalId(externalId));
    }

    [Fact]
    public async Task SeedAdmin_UsersExist_DoesNotAddSecondUser()
    {
        var userRepository = new TestUserRepository();
        var authService = CreateService(userRepository);
        await authService.SeedAdmin("admin", "secret");
        await authService.SeedAdmin("admin2", "secret2");

        // Второй пользователь не создан: вход под admin2 невозможен
        await Assert.ThrowsAsync<UserException>(() => authService.Login("admin2", "secret2"));
    }
}
