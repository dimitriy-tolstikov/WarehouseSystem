using System.Net;
using System.Text;
using Warehouse.Application.Services;

namespace Warehouse.Tests.Application;

/// <summary>
/// Прокси picker'ов CRM/billing: деградация в пустой результат вместо исключений,
/// проброс X-Service-Token и парсинг upstream-ответа.
/// </summary>
public class IntegrationPickerProxyServiceTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        public int CallCount { get; private set; }
        public Uri? LastUri { get; private set; }
        public string? LastServiceToken { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastUri = request.RequestUri;
            LastServiceToken = request.Headers.TryGetValues("X-Service-Token", out var values)
                ? string.Join(",", values)
                : null;
            return Task.FromResult(_responder(request));
        }
    }

    private sealed class FakeFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public FakeFactory(HttpMessageHandler handler) => _client = new HttpClient(handler);

        public HttpClient CreateClient(string name = "") => _client;
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string body)
        => new HttpResponseMessage(code)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private static IntegrationPickerProxyService Proxy(HttpMessageHandler handler, string? crmBaseUrl = "http://crm:8000", string? billingBaseUrl = "http://billing:8000")
        => new(new FakeFactory(handler), crmBaseUrl, billingBaseUrl, "secret-token");

    [Fact]
    public async Task EmptyBaseUrl_ReturnsEmptyWithoutHttpCall()
    {
        var handler = new FakeHandler(_ => throw new InvalidOperationException("must not be called"));

        var result = await Proxy(handler, crmBaseUrl: "").GetCrmClientsAsync("abc");

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task UpstreamError_ReturnsEmptyInsteadOfThrowing()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.InternalServerError, "{}"));

        var result = await Proxy(handler).GetBillingInvoicesAsync("inv", "issued");

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
    }

    [Fact]
    public async Task CrmClients_ParsesItemsAndSendsTokenAndQuery()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"items":[{"id":7,"label":"ООО Ромашка","sublabel":"Москва","status":"active"}],"total":1}"""));

        var result = await Proxy(handler).GetCrmClientsAsync("ромашка");

        Assert.Equal("http://crm:8000/api/clients/picker?q=" + Uri.EscapeDataString("ромашка"), handler.LastUri?.AbsoluteUri);
        Assert.Equal("secret-token", handler.LastServiceToken);
        Assert.Equal(1, result.Total);
        var item = Assert.Single(result.Items);
        Assert.Equal("7", item.Id);
        Assert.Equal("ООО Ромашка", item.Label);
        Assert.Equal("Москва", item.Sublabel);
        Assert.Equal("active", item.Status);
    }

    [Fact]
    public async Task BillingInvoices_ParsesAmountAndStatusParam()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"items":[{"id":"inv-1","label":"Счёт №1","amount":1500,"status":"issued"}],"total":5}"""));

        var result = await Proxy(handler).GetBillingInvoicesAsync(null, "issued");

        Assert.Equal("http://billing:8000/api/service/invoices/picker?status=issued", handler.LastUri?.AbsoluteUri);
        Assert.Equal(5, result.Total);
        var item = Assert.Single(result.Items);
        Assert.Equal("1500", item.Amount);
        Assert.Equal("issued", item.Status);
    }
}
