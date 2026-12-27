using System.Net;
using System.Text;
using Warehouse.Application.Services;
using Warehouse.Contracts.Application;
using Warehouse.Contracts.Exceptions;
using Warehouse.Domain.Models;
using Warehouse.Tests.TestInfrastructure;

namespace Warehouse.Tests.Application;

public class BillingGateTests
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

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            throw new HttpRequestException("network down");
        }
    }

    private sealed class FakeFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public FakeFactory(HttpMessageHandler handler) => _client = new HttpClient(handler);

        public HttpClient CreateClient(string name = "") => _client;
    }

    /// <summary>Заглушка гейта для тестов ShipmentService, не связанных с billing</summary>
    internal sealed class AllowAllBillingGate : IBillingGate
    {
        public Task EnsureInvoicePaidAsync(string? invoiceId, string? expectedSource = null, string? expectedExternalId = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string body)
        => new HttpResponseMessage(code)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private static BillingGate Gate(HttpMessageHandler handler)
        => new BillingGate(new FakeFactory(handler), "http://billing:8000", "secret-token");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyInvoiceId_NoHttpRequest(string? invoiceId)
    {
        var handler = new FakeHandler(_ => throw new InvalidOperationException("must not be called"));

        await Gate(handler).EnsureInvoicePaidAsync(invoiceId);

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task PaidInvoice_Passes_AndSendsServiceToken()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"id":"inv-1","status":"paid","object_source":"warehouse","object_external_id":"42"}"""));

        await Gate(handler).EnsureInvoicePaidAsync("inv-1", "warehouse", "42");

        Assert.Equal(1, handler.CallCount);
        Assert.Equal("http://billing:8000/api/invoices/inv-1/status", handler.LastUri?.AbsoluteUri);
        Assert.Equal("secret-token", handler.LastServiceToken);
    }

    [Theory]
    [InlineData("""{"status":"paid","object_source":"warehouse","object_external_id":"999"}""")]
    [InlineData("""{"status":"paid","object_source":"tasks","object_external_id":"42"}""")]
    public async Task PaidButBoundToOtherObject_Throws(string body)
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, body));

        var ex = await Assert.ThrowsAsync<UserException>(
            () => Gate(handler).EnsureInvoicePaidAsync("inv-1", "warehouse", "42"));

        Assert.Contains("billing gate: invoice is not bound to this shipment", ex.Message);
    }

    [Theory]
    [InlineData("""{"status":"paid"}""")]
    [InlineData("""{"status":"paid","object_source":"","object_external_id":""}""")]
    [InlineData("""{"status":"paid","object_source":"warehouse"}""")]
    public async Task PaidWithoutBinding_Throws(string body)
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, body));

        var ex = await Assert.ThrowsAsync<UserException>(
            () => Gate(handler).EnsureInvoicePaidAsync("inv-1", "warehouse", "42"));

        Assert.Contains("billing gate: invoice is not bound to this shipment", ex.Message);
    }

    [Fact]
    public async Task IssuedInvoice_Throws()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"status":"issued"}"""));

        var ex = await Assert.ThrowsAsync<UserException>(() => Gate(handler).EnsureInvoicePaidAsync("inv-1"));

        Assert.Contains("billing gate", ex.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task NonOkResponse_ThrowsFailClosed(HttpStatusCode code)
    {
        var handler = new FakeHandler(_ => Json(code, """{}"""));

        await Assert.ThrowsAsync<UserException>(() => Gate(handler).EnsureInvoicePaidAsync("inv-1"));
    }

    [Fact]
    public async Task NetworkError_ThrowsFailClosed()
    {
        var handler = new ThrowingHandler();

        await Assert.ThrowsAsync<UserException>(() => Gate(handler).EnsureInvoicePaidAsync("inv-1"));

        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task MissingBaseUrl_WithInvoice_ThrowsFailClosed()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"status":"paid"}"""));
        var gate = new BillingGate(new FakeFactory(handler), "", "secret-token");

        await Assert.ThrowsAsync<UserException>(() => gate.EnsureInvoicePaidAsync("inv-1"));

        Assert.Equal(0, handler.CallCount);
    }

    // --- Гейт на уровне ShipmentService.ChangeStateAsync ---

    private static ShipmentEntity Shipment(long id, bool isApprove, string? invoiceId)
        => new ShipmentEntity
        {
            Id = id,
            Number = $"О{id}",
            Date = new DateOnly(2026, 1, 1),
            ClientId = 1,
            IsApprove = isApprove,
            InvoiceId = invoiceId,
            ShipmentItems = new List<ShipmentItemEntity>
            {
                new ShipmentItemEntity { Id = 1, ResourceId = 1, UnitId = 1, Quantity = 4 }
            }
        };

    private static async Task<(ShipmentService Service, TestShipmentRepository Repo)> ServiceWith(
        ShipmentEntity shipment, IBillingGate gate)
    {
        var repo = new TestShipmentRepository();
        await repo.EditItem(shipment);
        var balanceRepository = new TestBalanceRepository();
        await balanceRepository.EditItem(new BalanceEntity { Id = 1, ResourceId = 1, UnitId = 1, Quantity = 10 });
        return (new ShipmentService(repo, new BalanceService(balanceRepository), new TestUnitOfWork(), gate), repo);
    }

    [Fact]
    public async Task ChangeState_Approve_UnpaidInvoice_DoesNotApprove()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"status":"issued"}"""));
        var (service, repo) = await ServiceWith(Shipment(1, false, "inv-1"), Gate(handler));

        await Assert.ThrowsAsync<UserException>(() => service.ChangeStateAsync(1, "approve"));

        Assert.False((await repo.GetItem(1)).IsApprove);
    }

    [Fact]
    public async Task ChangeState_Approve_PaidButBoundToOtherShipment_DoesNotApprove()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"status":"paid","object_source":"warehouse","object_external_id":"999"}"""));
        var (service, repo) = await ServiceWith(Shipment(1, false, "inv-1"), Gate(handler));

        var ex = await Assert.ThrowsAsync<UserException>(() => service.ChangeStateAsync(1, "approve"));

        Assert.Contains("billing gate: invoice is not bound to this shipment", ex.Message);
        Assert.False((await repo.GetItem(1)).IsApprove);
    }

    [Fact]
    public async Task ChangeState_Approve_PaidAndBoundToThisShipment_Approves()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"status":"paid","object_source":"warehouse","object_external_id":"1"}"""));
        var (service, repo) = await ServiceWith(Shipment(1, false, "inv-1"), Gate(handler));

        await service.ChangeStateAsync(1, "approve");

        Assert.True((await repo.GetItem(1)).IsApprove);
    }

    [Fact]
    public async Task ChangeState_Approve_WithoutInvoice_NoBillingCall()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"status":"paid"}"""));
        var (service, repo) = await ServiceWith(Shipment(1, false, null), Gate(handler));

        await service.ChangeStateAsync(1, "approve");

        Assert.Equal(0, handler.CallCount);
        Assert.True((await repo.GetItem(1)).IsApprove);
    }

    [Fact]
    public async Task ChangeState_DisApprove_DoesNotCallBilling()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"status":"issued"}"""));
        var (service, repo) = await ServiceWith(Shipment(1, true, "inv-1"), Gate(handler));

        await service.ChangeStateAsync(1, "disApprove");

        Assert.Equal(0, handler.CallCount);
        Assert.False((await repo.GetItem(1)).IsApprove);
    }
}
