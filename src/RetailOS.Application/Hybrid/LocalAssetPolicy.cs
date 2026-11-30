namespace RetailOS.Application.Hybrid;

public static class LocalAssetPolicy
{
    public const string Host = "retailos.local";
    public const string StartUri = "https://retailos.local/preview/index.html";

    /// <summary>Checks whether a URI belongs to the permitted local asset origin.</summary>
    public static bool IsAllowed(string? address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort
            || !string.Equals(uri.Host, Host, StringComparison.OrdinalIgnoreCase)
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            return false;

        return uri.AbsolutePath is "/preview/index.html" or "/preview/preview.css"
            or "/preview/preview.js" or "/tokens.json";
    }
}
