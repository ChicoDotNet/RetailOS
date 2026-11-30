using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using RetailOS.Application.Shell;
using RetailOS.Domain.Pricing;
using Windows.UI.ViewManagement;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly ShellNavigation navigation = new();
    private readonly CultureInfo culture = CultureInfo.GetCultureInfo("es-MX");
    private AccessibilitySettings? accessibility;
    private JsonElement themes;
    private bool initialized;
    private System.Diagnostics.Process? companion;
    private RetailOS.Application.Identity.ILocalIdentity? identity;
    private string? sessionToken;
    private bool identityBusy;
    private bool identityLoaded;

    /// <summary>Initializes the main window and navigation.</summary>
    public MainWindow()
    {
        StartupDiagnostics.Write("MainWindow: before InitializeComponent");
        InitializeComponent();
        StartupDiagnostics.Write("MainWindow: XAML loaded");
        using (var tokens = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "tokens.json"))))
            themes = tokens.RootElement.GetProperty("themes").Clone();
        StartupDiagnostics.Write("MainWindow: tokens loaded");
        initialized = true;
        ShellRoot.ActualThemeChanged += (_, _) => ApplyPalette();
        try
        {
            accessibility = new AccessibilitySettings();
            accessibility.HighContrastChanged += Accessibility_HighContrastChanged;
            Closed += (_, _) =>
            {
                if (accessibility is not null) accessibility.HighContrastChanged -= Accessibility_HighContrastChanged;
            };
        }
        catch (System.Runtime.InteropServices.COMException ex)
        {
            StartupDiagnostics.Write("MainWindow: accessibility API unavailable", ex);
            accessibility = null;
        }
        VersionText.Text = $"Versión {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)} · I11";
        Navigation.SelectedItem = HomeItem;
        ShowPage();
        ApplyPalette();
        StartupDiagnostics.Write("MainWindow: initialization complete");
        ShellRoot.Loaded += ShellRoot_Loaded;
        Closed += (_, _) => identity?.Logout(sessionToken);
    }

    private void Navigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (!initialized || args.SelectedItem is not NavigationViewItem item || !navigation.TryNavigate(item.Tag as string)) return;
        ShowPage();
        if (navigation.Current == ShellPage.Catalog) _ = RefreshCatalogSafeAsync();
        if (navigation.Current == ShellPage.Inventory) _ = RefreshInventorySafeAsync();
        if (navigation.Current == ShellPage.Settings && identityLoaded && !identityBusy) _ = RefreshIdentitySafeAsync();
    }

    private void OpenCompanion_Click(object sender, RoutedEventArgs args)
    {
        try
        {
            if (companion is { HasExited: false })
            {
                CompanionStatus.Text = "La herramienta ya está abierta; selecciónala en la barra de tareas.";
                return;
            }
            companion?.Dispose();
            var path = Path.Combine(AppContext.BaseDirectory, "tools", "RetailOS.Desktop.WinForms.exe");
            if (!File.Exists(path))
            {
                CompanionStatus.Text = "La herramienta no está instalada. Ejecuta scripts/run-hybrid.ps1.";
                return;
            }
            companion = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
            {
                WorkingDirectory = Path.GetDirectoryName(path)!,
                UseShellExecute = false
            });
            CompanionStatus.Text = companion is null ? "No se pudo abrir la herramienta." : "Herramienta abierta en una ventana independiente.";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            CompanionStatus.Text = "No se pudo iniciar la herramienta. Revisa el paquete de desarrollo.";
        }
    }

    private void Pricing_Click(object sender, RoutedEventArgs args)
    {
        Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().First(item => Equals(item.Tag, "pricing"));
    }

    private void ShowPage()
    {
        var current = navigation.Current;
        HomePage.Visibility = current == ShellPage.Home ? Visibility.Visible : Visibility.Collapsed;
        PricingPage.Visibility = current == ShellPage.Pricing ? Visibility.Visible : Visibility.Collapsed;
        CatalogPage.Visibility = current == ShellPage.Catalog ? Visibility.Visible : Visibility.Collapsed;
        InventoryPage.Visibility = current == ShellPage.Inventory ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = current == ShellPage.Settings ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = current switch
        {
            ShellPage.Pricing => "Simulador de precios",
            ShellPage.Settings => "Configuración",
            ShellPage.Catalog => "Catálogo de productos",
            ShellPage.Inventory => "Compras e inventario",
            _ => "Centro de operaciones"
        };
        Subtitle.Text = current switch { ShellPage.Pricing => "Protege el margen comercial", ShellPage.Catalog => "Productos, departamentos y unidades", ShellPage.Inventory => "Proveedores, compras y existencias por sucursal", _ => "RetailOS · Fundamentos de producto" };
    }

    private void Calculate_Click(object sender, RoutedEventArgs args)
    {
        const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
        if (!decimal.TryParse(CostInput.Text, style, culture, out var cost))
        {
            PriceResult.Text = "Ingresa un costo válido.";
            CostInput.Focus(FocusState.Programmatic);
            return;
        }
        if (!decimal.TryParse(MarginInput.Text, style, culture, out var percent))
        {
            PriceResult.Text = "Ingresa un margen válido.";
            MarginInput.Focus(FocusState.Programmatic);
            return;
        }
        try
        {
            var selected = (ComboBoxItem)IncrementInput.SelectedItem;
            var increment = decimal.Parse((string)selected.Tag, CultureInfo.InvariantCulture);
            var price = MarginPrice.Calculate(cost, percent / 100m, increment);
            PriceResult.Text = $"Precio sugerido: {price.ToString("C2", culture)}";
        }
        catch (ArgumentOutOfRangeException)
        {
            PriceResult.Text = "El costo no puede ser negativo; el margen debe ser de 0 a menos de 100%.";
        }
        catch (OverflowException)
        {
            PriceResult.Text = "El importe excede el rango admitido. Reduce el costo o el margen.";
        }
    }

    private void Theme_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized || ThemeInput.SelectedItem is not ComboBoxItem item) return;
        ShellRoot.RequestedTheme = (item.Tag as string) switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        ApplyPalette();
    }

    private void Accessibility_HighContrastChanged(AccessibilitySettings sender, object args)
        => ShellRoot.DispatcherQueue.TryEnqueue(ApplyPalette);

    private void ApplyPalette()
    {
        if (!initialized) return;
        if (accessibility is null || accessibility.HighContrast)
        {
            ShellRoot.ClearValue(Panel.BackgroundProperty);
            StatusCard.ClearValue(Border.BackgroundProperty);
            return;
        }
        var palette = themes.GetProperty(ShellRoot.ActualTheme == ElementTheme.Dark ? "dark" : "light");
        ShellRoot.Background = Brush(palette.GetProperty("background").GetString()!);
        StatusCard.Background = Brush(palette.GetProperty("surface").GetString()!);
    }

    private static SolidColorBrush Brush(string hex)
    {
        var value = Convert.ToUInt32(hex[1..], 16);
        return new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value));
    }
}
