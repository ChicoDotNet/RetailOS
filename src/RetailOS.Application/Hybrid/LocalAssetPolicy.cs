namespace RetailOS.Application.Hybrid;

public static class LocalAssetPolicy
{
    public const string Host = "retailos.local";
    public const string StartUri = "https://retailos.local/preview/index.html";

    public static bool IsAllowed(string? address) => throw new NotImplementedException("I04 RED: local WebView2 boundary");
}
