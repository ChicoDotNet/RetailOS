using System.Net;
using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Plugins;

/// <summary>Downloads bounded data packages from a publisher-provisioned HTTPS directory. Authentication is performed separately before installation.</summary>
public sealed class IndustryPackageDownload(HttpClient client, Uri publisherDirectory)
{
    /// <summary>Fetches the package for a known module from the configured HTTPS directory; rejects redirects and oversized responses.</summary>
    public async Task<byte[]> DownloadAsync(string moduleId, CancellationToken ct = default)
    {
        if (!MexicanIndustryCatalog.Modules.Any(x => x.Id == moduleId))
            throw new ArgumentException("Unknown module.", nameof(moduleId));
        if (!publisherDirectory.IsAbsoluteUri || publisherDirectory.Scheme != Uri.UriSchemeHttps ||
            publisherDirectory.UserInfo.Length != 0 || publisherDirectory.Query.Length != 0 ||
            publisherDirectory.Fragment.Length != 0 || !publisherDirectory.AbsolutePath.EndsWith('/'))
            throw new ArgumentException("Expected a configured HTTPS directory.");
        var url = new Uri(publisherDirectory, moduleId + ".retailplugin");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        if (response.StatusCode != HttpStatusCode.OK || response.RequestMessage?.RequestUri != url)
            throw new InvalidDataException("Unexpected publisher response.");
        var length = response.Content.Headers.ContentLength;
        if (length is <= 0 or > IndustryPackageCodec.MaxEnvelopeBytes)
            throw new InvalidDataException("Invalid package size.");
        await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
        using var data = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = await stream.ReadAsync(buffer.AsMemory(), deadline.Token)) != 0)
        {
            if (data.Length + count > IndustryPackageCodec.MaxEnvelopeBytes)
                throw new InvalidDataException("Package too large.");
            data.Write(buffer, 0, count);
        }
        if (data.Length == 0 || (length.HasValue && data.Length != length.Value))
            throw new InvalidDataException("Incomplete package.");
        return data.ToArray();
    }
}
