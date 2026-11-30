using System.Net;
using System.Net.Http.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Branch;
using RetailOS.Application.Identity;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class BranchServiceClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var result = response(request);
            result.RequestMessage ??= request;
            return Task.FromResult(result);
        }
    }

    /// <summary>Requires HTTPS outside loopback and disallows endpoint paths or embedded credentials.</summary>
    [TestMethod]
    public void EndpointPolicyFailsClosed()
    {
        Assert.AreEqual("http://127.0.0.1:5187/", BranchServiceClient.ValidateEndpoint(new("http://127.0.0.1:5187")).AbsoluteUri);
        Assert.AreEqual("https://branch.example.test:7443/", BranchServiceClient.ValidateEndpoint(new("https://branch.example.test:7443")).AbsoluteUri);
        Assert.ThrowsException<ArgumentException>(() => BranchServiceClient.ValidateEndpoint(new("http://branch.example.test:7443")));
        Assert.ThrowsException<ArgumentException>(() => BranchServiceClient.ValidateEndpoint(new("https://u:p@branch.example.test:7443")));
        Assert.ThrowsException<ArgumentException>(() => BranchServiceClient.ValidateEndpoint(new("https://branch.example.test:7443/api")));
    }

    /// <summary>Pairs, logs in and sends both terminal and user credentials on business requests.</summary>
    [TestMethod]
    public async Task PairLoginAndBusinessRequestUseExpectedCredentials()
    {
        var terminal = new TerminalCredential(Guid.NewGuid(), Guid.NewGuid(), new string('A', 64));
        const string userToken = "synthetic-user-token";
        var calls = 0;
        using var client = new BranchServiceClient(new Handler(request =>
        {
            calls++;
            if (request.RequestUri!.AbsolutePath == "/api/v1/pair/redeem")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(terminal) };
            Assert.AreEqual(terminal.TerminalId.ToString("D"), request.Headers.GetValues("X-RetailOS-Terminal-Id").Single());
            Assert.AreEqual(terminal.Secret, request.Headers.GetValues("X-RetailOS-Terminal-Secret").Single());
            if (request.RequestUri.AbsolutePath == "/api/v1/session/login")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new BranchRemoteSession(userToken, "owner", "Owner", DateTimeOffset.UtcNow.AddHours(1), "Sucursal")) };
            Assert.AreEqual("Bearer", request.Headers.Authorization!.Scheme);
            Assert.AreEqual(userToken, request.Headers.Authorization.Parameter);
            if (request.RequestUri.AbsolutePath == "/api/v1/session/logout") return new(HttpStatusCode.NoContent);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(Array.Empty<BranchProductDto>()) };
        }), new Uri("https://branch.example.test:7443/"));
        Assert.IsNotNull(await client.PairAsync("ABC"));
        Assert.IsNotNull(await client.LoginAsync("owner", "synthetic password"));
        Assert.AreEqual(0, (await client.SearchAsync("limon")).Count);
        await client.LogoutAsync();
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => client.SearchAsync("limon"));
        Assert.AreEqual(4, calls);
    }

    /// <summary>Invalid pairing and login responses do not create authenticated client state.</summary>
    [TestMethod]
    public async Task InvalidAuthenticationDoesNotCreateSession()
    {
        using var client = new BranchServiceClient(new Handler(_ => new(HttpStatusCode.Unauthorized)), new Uri("https://branch.example.test/"));
        Assert.IsNull(await client.PairAsync("BAD"));
        client.UseTerminal(new(Guid.NewGuid(), Guid.NewGuid(), new string('B', 64)));
        Assert.IsNull(await client.LoginAsync("owner", "wrong"));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => client.SearchAsync(""));
    }

    /// <summary>Looks up an exact receipt through authorized HTTP and treats a missing sale as not found, not as permission.</summary>
    [TestMethod]
    public async Task ReceiptLookupUsesAuthenticatedRouteAndHandlesMissingAndDenied()
    {
        var id = Guid.NewGuid();
        var terminal = new TerminalCredential(Guid.NewGuid(), Guid.NewGuid(), new string('C', 64));
        var receipt = new RetailOS.Application.Sales.TrainingReceipt(id, Guid.NewGuid(), Guid.NewGuid(),
            DateTimeOffset.UtcNow, [], 25m, 50m, 25m);
        var allow = true;
        using var client = new BranchServiceClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/v1/session/login")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(
                    new BranchRemoteSession("session", "owner", "Owner", DateTimeOffset.UtcNow.AddHours(1), "Demo")) };
            Assert.AreEqual("Bearer", request.Headers.Authorization?.Scheme);
            Assert.AreEqual("session", request.Headers.Authorization?.Parameter);
            Assert.AreEqual(terminal.TerminalId.ToString("D"), request.Headers.GetValues("X-RetailOS-Terminal-Id").Single());
            if (!allow) return new(HttpStatusCode.Unauthorized);
            return request.RequestUri.AbsolutePath switch
            {
                var x when x == $"/api/v1/receipts/{id:D}" =>
                    new(HttpStatusCode.OK) { Content = JsonContent.Create(receipt) },
                _ => new(HttpStatusCode.NotFound)
            };
        }), new Uri("https://branch.example.test/"));
        client.UseTerminal(terminal);
        Assert.IsNotNull(await client.LoginAsync("owner", "synthetic password"));
        Assert.AreEqual(id, (await client.FindReceiptAsync(id))!.SaleId);
        Assert.IsNull(await client.FindReceiptAsync(Guid.NewGuid()));
        allow = false;
        await Assert.ThrowsExceptionAsync<UnauthorizedAccessException>(() => client.FindReceiptAsync(id));
    }
}
