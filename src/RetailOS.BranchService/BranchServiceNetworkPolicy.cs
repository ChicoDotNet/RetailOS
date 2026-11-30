using System.Net;

namespace RetailOS.BranchService;

public static class BranchServiceNetworkPolicy
{
    /// <summary>Validates an explicit service binding; HTTP is accepted only on loopback and LAN exposure requires HTTPS plus explicit opt-in.</summary>
    public static Uri Validate(string value, bool allowLan)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.AbsolutePath != "/")
            throw new InvalidOperationException("Branch binding must be an origin URL without path, credentials, query or fragment.");
        var loopback = uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            (IPAddress.TryParse(uri.Host, out var ip) && IPAddress.IsLoopback(ip));
        if (loopback)
        {
            if (uri.Scheme is not ("http" or "https")) throw new InvalidOperationException("Loopback binding requires HTTP or HTTPS.");
            return uri;
        }
        if (!allowLan || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("LAN binding requires explicit opt-in and HTTPS.");
        return uri;
    }
}
