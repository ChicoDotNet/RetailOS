using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Plugins;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class IndustryPackageDownloadTests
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

    /// <summary>Downloads from the configured directory using an allowlisted industry identity.</summary>
    [TestMethod]
    public async Task UsesConfiguredHttpsDirectory()
    {
        using var client = new HttpClient(new Handler(request =>
        {
            Assert.AreEqual("https://example.invalid/catalogs/butchery.retailplugin", request.RequestUri!.AbsoluteUri);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
        }));
        var download = new IndustryPackageDownload(client, new Uri("https://example.invalid/catalogs/"));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, await download.DownloadAsync("butchery"));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => download.DownloadAsync("../invalid"));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => new IndustryPackageDownload(client, new Uri("http://example.invalid/")).DownloadAsync("butchery"));
    }

    /// <summary>Rejects redirects, oversize responses and unexpected response URLs.</summary>
    [TestMethod]
    public async Task InvalidResponsesAreRejected()
    {
        var endpoint = new Uri("https://example.invalid/");
        using var redirect = new HttpClient(new Handler(_ => new(HttpStatusCode.Redirect)));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new IndustryPackageDownload(redirect, endpoint).DownloadAsync("butchery"));
        using var oversized = new HttpClient(new Handler(_ => new(HttpStatusCode.OK)
            { Content = new ByteArrayContent(new byte[IndustryPackageCodec.MaxEnvelopeBytes + 1]) }));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new IndustryPackageDownload(oversized, endpoint).DownloadAsync("butchery"));
        using var wrong = new HttpClient(new Handler(_ => new(HttpStatusCode.OK)
            { RequestMessage = new(HttpMethod.Get, "https://other.invalid/butchery.retailplugin"), Content = new ByteArrayContent([1]) }));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new IndustryPackageDownload(wrong, endpoint).DownloadAsync("butchery"));
    }
}
