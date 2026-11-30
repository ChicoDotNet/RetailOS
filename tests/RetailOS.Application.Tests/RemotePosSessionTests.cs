using System.Net;
using System.Net.Http.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Branch;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Sales;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class RemotePosSessionTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = respond(request);
            response.RequestMessage ??= request;
            return Task.FromResult(response);
        }
    }

    /// <summary>Runs the existing POS cart and checkout logic against the typed branch HTTP backend without SQLite access on the client.</summary>
    [TestMethod]
    public async Task PosSessionUsesRemoteCatalogPriceAndCheckoutBackend()
    {
        var terminal = new TerminalCredential(Guid.NewGuid(), Guid.NewGuid(), new string('A', 64));
        var list = new PriceListInfo(Guid.NewGuid(), "Menudeo");
        var unit = UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
        var product = CatalogProduct.Create(Guid.NewGuid(), "SKU-1", "Producto remoto", Guid.NewGuid(), ProductKind.Stocked,
            unit, unit, unit, []);
        var entry = new ProductEntry(product, 1, true);
        var ruleId = Guid.NewGuid();
        var checkoutCalls = 0;
        using var client = new BranchServiceClient(new Handler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/v1/session/login")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new BranchRemoteSession("remote-token", "cashier", "Cashier", DateTimeOffset.UtcNow.AddHours(1), "Sucursal")) };
            if (path == "/api/v1/session/check")
                return new(HttpStatusCode.NoContent);
            if (path == "/api/v1/prices/lists")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { list }) };
            if (path == "/api/v1/catalog/search")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { BranchProductDto.FromEntry(entry) }) };
            if (path == "/api/v1/prices/quote")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new SalePrice(product.Id, 1, ruleId, 1, 25m, false)) };
            if (path == "/api/v1/checkout")
            {
                checkoutCalls++;
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new CheckoutResult(CheckoutStatus.Success)) };
            }
            return new(HttpStatusCode.NotFound);
        }), new Uri("https://branch.example.test/"));
        client.UseTerminal(terminal);
        Assert.IsNotNull(await client.LoginAsync("cashier", "synthetic password"));
        var backend = new BranchPosBackend(client);
        var pos = new PosSession(backend);
        Assert.AreEqual(PosStatus.Success, (await pos.OpenAsync(list.Id)).Status);
        var cart = (await pos.AddCodeAsync("SKU-1", 2m)).Cart!;
        Assert.AreEqual(50m, cart.Total);
        var result = await pos.CheckoutCashAsync(backend, 50m);
        Assert.AreEqual(CheckoutStatus.Success, result.Checkout.Status);
        Assert.AreEqual(0, result.Workspace.Cart!.Lines.Count);
        Assert.AreEqual(1, checkoutCalls);
    }

    /// <summary>Maps remote authorization loss to the existing POS denied state without inventing a new cart.</summary>
    [TestMethod]
    public async Task RemoteAuthorizationLossClearsWorkspace()
    {
        var terminal = new TerminalCredential(Guid.NewGuid(), Guid.NewGuid(), new string('B', 64));
        var logged = false;
        using var client = new BranchServiceClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/v1/session/login")
            {
                logged = true;
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new BranchRemoteSession("token", "cashier", "Cashier", DateTimeOffset.UtcNow.AddHours(1), "Sucursal")) };
            }
            return new(logged ? HttpStatusCode.Unauthorized : HttpStatusCode.Unauthorized);
        }), new Uri("https://branch.example.test/"));
        client.UseTerminal(terminal);
        await client.LoginAsync("cashier", "password");
        var pos = new PosSession(new BranchPosBackend(client));
        Assert.AreEqual(PosStatus.Denied, (await pos.OpenAsync(Guid.NewGuid())).Status);
        Assert.IsNull((await pos.ReadAsync()).Cart);
    }

    private sealed class UncertainBackend(ProductEntry product, PriceListInfo list, SalePrice price) : IPosReadBackend, IPosCheckoutBackend
    {
        public readonly List<CheckoutCommand> Commands = [];
        private bool fail = true;
        /// <inheritdoc/>
        public Task<bool> IsAuthorizedAsync(CancellationToken ct = default) => Task.FromResult(true);
        /// <inheritdoc/>
        public Task<PriceBookResult<IReadOnlyList<PriceListInfo>>> ListsAsync(CancellationToken ct = default) =>
            Task.FromResult(new PriceBookResult<IReadOnlyList<PriceListInfo>>(PriceBookStatus.Success, new[] { list }));
        /// <inheritdoc/>
        public Task<CatalogResult<IReadOnlyList<ProductEntry>>> SearchAsync(string query, int limit, CancellationToken ct = default) =>
            Task.FromResult(new CatalogResult<IReadOnlyList<ProductEntry>>(CatalogStatus.Success, new[] { product }));
        /// <inheritdoc/>
        public Task<PriceBookResult<SalePrice>> QuoteAsync(Guid productId, Guid listId, decimal quantity, CancellationToken ct = default) =>
            Task.FromResult(new PriceBookResult<SalePrice>(PriceBookStatus.Success, price));
        /// <inheritdoc/>
        public Task<CheckoutResult> CommitAsync(CheckoutCommand command, CancellationToken ct = default)
        {
            Commands.Add(command);
            if (fail) { fail = false; throw new HttpRequestException("Synthetic uncertain network result."); }
            return Task.FromResult(new CheckoutResult(CheckoutStatus.Success));
        }
    }

    /// <summary>Retains the exact sale identifier after an uncertain network checkout and rejects a changed tender until resolved.</summary>
    [TestMethod]
    public async Task UncertainRemoteCheckoutRetriesExactCommand()
    {
        var list = new PriceListInfo(Guid.NewGuid(), "Menudeo");
        var unit = UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
        var catalogProduct = CatalogProduct.Create(Guid.NewGuid(), "NET-1", "Producto", Guid.NewGuid(), ProductKind.Stocked,
            unit, unit, unit, []);
        var entry = new ProductEntry(catalogProduct, 1, true);
        var price = new SalePrice(catalogProduct.Id, 1, Guid.NewGuid(), 1, 30m, false);
        var backend = new UncertainBackend(entry, list, price);
        var pos = new PosSession(backend);
        Assert.AreEqual(PosStatus.Success, (await pos.OpenAsync(list.Id)).Status);
        Assert.AreEqual(30m, (await pos.AddCodeAsync("NET-1", 1)).Cart!.Total);
        await Assert.ThrowsExceptionAsync<HttpRequestException>(() => pos.CheckoutCashAsync(backend, 50m));
        Assert.AreEqual(backend.Commands[0].SaleId, pos.PendingSaleId);
        Assert.AreEqual(CheckoutStatus.Conflict, (await pos.CheckoutCashAsync(backend, 60m)).Checkout.Status);
        var result = await pos.CheckoutCashAsync(backend, 50m);
        Assert.AreEqual(CheckoutStatus.Success, result.Checkout.Status);
        Assert.AreEqual(2, backend.Commands.Count);
        Assert.AreEqual(backend.Commands[0].SaleId, backend.Commands[1].SaleId);
        Assert.AreEqual(backend.Commands[0], backend.Commands[1]);
        Assert.IsNull(pos.PendingSaleId);
    }
}
