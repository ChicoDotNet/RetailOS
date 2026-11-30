using Microsoft.UI.Xaml;

namespace RetailOS.Desktop.WinUI;

public partial class App : Microsoft.UI.Xaml.Application
{
    private Window? window;

    /// <summary>Initializes the WinUI application.</summary>
    public App()
    {
        StartupDiagnostics.Write("App: constructor entered");
        UnhandledException += (_, args) => StartupDiagnostics.Write("App: unhandled XAML exception", args.Exception);
        try
        {
            InitializeComponent();
            StartupDiagnostics.Write("App: resources initialized");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("App: resource initialization failed", ex);
            throw;
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        StartupDiagnostics.Write("App: OnLaunched entered");
        try
        {
            window = new MainWindow();
            window.Activate();
            StartupDiagnostics.Write("App: window activated");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("App: launch failed", ex);
            throw;
        }
    }
}
