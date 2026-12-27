using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Warehouse.Tests.Integration;

namespace Warehouse.Tests.Api;

/// <summary>
/// API-тесты изоляции складов: каждый пользователь видит только свои склады и данные,
/// созданные на своём складе; чужие склады недоступны даже при явном X-Warehouse-Id.
/// </summary>
[Collection(PostgresCollection.Name)]
public class WarehouseIsolationApiTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public WarehouseIsolationApiTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [SkippableFact]
    public async Task Users_SeeOnlyOwnWarehousesAndData()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var tokenA = await RegisterAndGetToken($"usera{suffix}");
        var tokenB = await RegisterAndGetToken($"userb{suffix}");

        // У каждого свой склад, созданный при регистрации
        var warehousesA = await GetAll(tokenA, "/Warehouse/getAll");
        var warehousesB = await GetAll(tokenB, "/Warehouse/getAll");
        Assert.Single(warehousesA);
        Assert.Single(warehousesB);
        Assert.NotEqual(GetId(warehousesA[0]), GetId(warehousesB[0]));

        // A создаёт ресурс на своём складе
        var resourceId = await EditItem(tokenA, "/Resource/EditItem", new { id = 0, name = "Ресурс A", isArchive = false });

        // B не видит его ни в списке, ни по прямому id
        var resourcesB = await GetAll(tokenB, "/Resource/getAll");
        Assert.DoesNotContain(resourcesB, x => GetId(x) == resourceId);
        var getByB = await Send(tokenB, HttpMethod.Get, $"/Resource/getItem?id={resourceId}");
        Assert.Equal(HttpStatusCode.NotFound, getByB.StatusCode);

        // Чужие склады недоступны даже при явном заголовке
        var foreignWarehouse = await Send(tokenA, HttpMethod.Post, "/Resource/getAll",
            new { page = 1, pageSize = 10 }, GetId(warehousesB[0]).ToString());
        Assert.Equal(HttpStatusCode.NotFound, foreignWarehouse.StatusCode);

        // Ресурс с тем же именем у B создаётся без конфликта уникальности
        await EditItem(tokenB, "/Resource/EditItem", new { id = 0, name = "Ресурс A", isArchive = false });
        Assert.Single(await GetAll(tokenB, "/Resource/getAll"));
        Assert.Single(await GetAll(tokenA, "/Resource/getAll"));
    }

    [SkippableFact]
    public async Task Register_DuplicateLogin_Returns400()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);
        var login = $"dup{Guid.NewGuid():N}"[..20];

        var first = await _fixture.Client!.PostAsJsonAsync("/Auth/register", new { login, password = "secret-1" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await _fixture.Client.PostAsJsonAsync("/Auth/register", new { login, password = "secret-2" });
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
    }

    private async Task<string> RegisterAndGetToken(string login)
    {
        var response = await _fixture.Client!.PostAsJsonAsync("/Auth/register", new { login, password = "secret-123" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var responseElement = GetProperty(document.RootElement, "response");
        return GetProperty(responseElement, "token").GetString() ?? string.Empty;
    }

    private async Task<List<JsonElement>> GetAll(string token, string path)
    {
        var response = await Send(token, HttpMethod.Post, path, new { page = 1, pageSize = 50 });
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Ожидали 200, получили {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = GetProperty(document.RootElement, "response");
        // Grid-ответ: { items: [...] } внутри response либо сам массив
        var array = items.ValueKind == JsonValueKind.Array ? items : GetProperty(items, "items");
        return array.EnumerateArray().Select(x => x.Clone()).ToList();
    }

    private async Task<long> EditItem(string token, string path, object body)
    {
        var response = await Send(token, HttpMethod.Post, path, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return GetProperty(document.RootElement, "response").GetInt64();
    }

    private async Task<HttpResponseMessage> Send(string token, HttpMethod method, string path, object? body = null, string? warehouseHeader = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (warehouseHeader != null)
        {
            request.Headers.TryAddWithoutValidation("X-Warehouse-Id", warehouseHeader);
        }
        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }
        return await _fixture.Client!.SendAsync(request);
    }

    private static JsonElement GetProperty(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }
        throw new InvalidOperationException($"Свойство {name} не найдено в {element}");
    }

    private static long GetId(JsonElement element) => GetProperty(element, "id").GetInt64();
}
