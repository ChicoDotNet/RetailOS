namespace RetailOS.Desktop.WinUI;

internal static class StartupDiagnostics
{
    /// <summary>Records startup diagnostics without logging sensitive form data.</summary>
    public static void Write(string stage, Exception? exception = null)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Logs");
            Directory.CreateDirectory(folder);
            var detail = exception is null ? "" : $" | {exception.GetType().FullName} | 0x{exception.HResult:X8} | {exception.Message}{Environment.NewLine}{exception.StackTrace}";
            File.AppendAllText(Path.Combine(folder, "winui-startup.log"), $"{DateTimeOffset.UtcNow:O} [PID {Environment.ProcessId}] {stage}{detail}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("RetailOS startup log unavailable: {0}", ex.GetType().Name);
        }
    }
}
