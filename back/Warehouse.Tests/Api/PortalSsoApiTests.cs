using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Warehouse.Tests.Integration;

namespace Warehouse.Tests.Api;

/// <summary>
/// API-тесты portal SSO: гость портала по подписанным X-Auth-* получает локальный JWT,
/// новый гость автоматически получает склад с демо-данными, данные — только его.
/// </summary>
[Collection(PostgresCollection.Name)]
public class PortalSsoApiTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public PortalSsoApiTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [SkippableFact]
    public async Task PortalLogin_ValidSignature_CreatesGuestWithDemoWarehouseAndToken()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);
        var externalId = Guid.NewGuid().ToString();
        var email = $"guest-{externalId[..8]}@guest.dev";

        var token = await PortalLogin(externalId, email, Sign(externalId));

        // На складе гостя уже есть демо-данные
        var resources = await GetAll(token, "/Resource/getAll");
        Assert.NotEmpty(resources);

        // Второй вход того же гостя не создаёт второй склад с демо-данными
        var warehousesBefore = await GetAll(token, "/Warehouse/getAll");
        var token2 = await PortalLogin(externalId, email, Sign(externalId));
        var warehousesAfter = await GetAll(token2, "/Warehouse/getAll");
        Assert.Equal(warehousesBefore.Count, warehousesAfter.Count);
        Assert.Single(warehousesAfter);
    }

    [SkippableFact]
    public async Task PortalLogin_BadSignature_Returns401()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);
        var externalId = Guid.NewGuid().ToString();

        using var request = PortalRequest(externalId, $"guest-{externalId[..8]}@guest.dev", new string('0', 64));
        var response = await _fixture.Client!.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SkippableFact]
    public async Task SignedPortalHeaders_WithoutJwt_AccessProtectedEndpoint()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.UnavailableReason);
        var externalId = Guid.NewGuid().ToString();
        var email = $"guest-{externalId[..8]}@guest.dev";

        // Прямой подписанный запрос без локального JWT: middleware провижинит гостя и пускает в [Authorize]
        using var okRequest = new HttpRequestMessage(HttpMethod.Post, "/Resource/getAll")
        {
            Content = JsonContent.Create(new { page = 1, pageSize = 10 })
        };
        AddPortalHeaders(okRequest, externalId, email, Sign(externalId));
        var ok = await _fixture.Client!.SendAsync(okRequest);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        // Поддельная подпись отсекается middleware до контроллера
        using var badRequest = new HttpRequestMessage(HttpMethod.Post, "/Resource/getAll")
        {
            Content = JsonContent.Create(new { page = 1, pageSize = 10 })
        };
        AddPortalHeaders(badRequest, Guid.NewGuid().ToString(), email, new string('f', 64));
        var bad = await _fixture.Client.SendAsync(badRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
    }

    private async Task<string> PortalLogin(string externalId, string email, string signature)
    {
        using var request = PortalRequest(externalId, email, signature);
        var response = await _fixture.Client!.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("response").GetProperty("token").GetString() ?? string.Empty;
    }

    private static HttpRequestMessage PortalRequest(string externalId, string email, string signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/Auth/portal")
        {
            Content = JsonContent.Create(Array.Empty<string>())
        };
        AddPortalHeaders(request, externalId, email, signature);
        return request;
    }

    private static void AddPortalHeaders(HttpRequestMessage request, string externalId, string email, string signature)
    {
        request.Headers.TryAddWithoutValidation("X-Auth-User-Id", externalId);
        request.Headers.TryAddWithoutValidation("X-Auth-User-Name", email[..email.IndexOf('@')]);
        request.Headers.TryAddWithoutValidation("X-Auth-User-Email", email);
        request.Headers.TryAddWithoutValidation("X-Auth-Signature", signature);
    }

    private static string Sign(string externalId)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(WarehouseApiFactory.PortalSigningSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(externalId))).ToLowerInvariant();
    }

    private async Task<List<JsonElement>> GetAll(string token, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new { page = 1, pageSize = 50 })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var response = await _fixture.Client!.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = document.RootElement.GetProperty("response").GetProperty("items");
        return items.EnumerateArray().Select(x => x.Clone()).ToList();
    }
}
