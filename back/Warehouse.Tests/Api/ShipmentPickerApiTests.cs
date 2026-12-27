using System.Net;
using System.Text.Json;
using Warehouse.Tests.Integration;

namespace Warehouse.Tests.Api;

/// <summary>
/// API-тесты сервисного picker'а отгрузок: GET /api/service/shipments/picker.
/// Доступ — только по X-Service-Token (Billing:ServiceToken), без JWT.
/// </summary>
[Collection(PostgresCollection.Name)]
public class ShipmentPickerApiTests : IClassFixture<ApiFixture>
{
    private const string PickerUrl = "/api/service/shipments/picker";

    private readonly ApiFixture _fixture;

    public ShipmentPickerApiTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [SkippableFact]
    public async Task Picker_NoServiceToken_Returns401()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);

        var response = await _fixture.Client!.GetAsync(PickerUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SkippableFact]
    public async Task Picker_WrongServiceToken_Returns401()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);

        using var request = new HttpRequestMessage(HttpMethod.Get, PickerUrl);
        request.Headers.TryAddWithoutValidation("X-Service-Token", "wrong-token");

        var response = await _fixture.Client!.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SkippableFact]
    public async Task Picker_ValidServiceToken_Returns200AndPickerShape()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);

        using var request = new HttpRequestMessage(HttpMethod.Get, PickerUrl);
        request.Headers.TryAddWithoutValidation("X-Service-Token", WarehouseApiFactory.ServiceToken);

        var response = await _fixture.Client!.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.TryGetProperty("items", out var items));
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
        Assert.True(document.RootElement.TryGetProperty("total", out var total));
        Assert.Equal(JsonValueKind.Number, total.ValueKind);
    }

    [SkippableFact]
    public async Task Picker_ValidJwtWithoutServiceToken_Returns401()
    {
        // JWT не заменяет сервисный токен: picker доступен только сервисам по X-Service-Token
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);

        var token = await AuthApiTests.LoginAndGetToken(
            _fixture.Client!, WarehouseApiFactory.AdminLogin, WarehouseApiFactory.AdminPassword);

        using var request = new HttpRequestMessage(HttpMethod.Get, PickerUrl);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _fixture.Client!.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
