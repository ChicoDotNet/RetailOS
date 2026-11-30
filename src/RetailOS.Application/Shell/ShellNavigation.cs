namespace RetailOS.Application.Shell;

public enum ShellPage { Home, Pricing, Settings, Catalog, Inventory }

/// <summary>Tracks only available destinations; unknown or unavailable routes never replace the current page.</summary>
public sealed class ShellNavigation
{
    public ShellPage Current { get; private set; } = ShellPage.Home;

    /// <summary>Attempts to change to a supported shell route.</summary>
    public bool TryNavigate(string? route)
    {
        ShellPage? next = route switch
        {
            "home" => ShellPage.Home,
            "pricing" => ShellPage.Pricing,
            "settings" => ShellPage.Settings,
            "catalog" => ShellPage.Catalog,
            "inventory" => ShellPage.Inventory,
            _ => null
        };
        if (next is null) return false;
        Current = next.Value;
        return true;
    }
}
