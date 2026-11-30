using System.ComponentModel;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using RetailOS.Application.Hardware;

namespace RetailOS.Desktop.WinForms.Hardware;

/// <summary>Explicit diagnostic job to a Windows queue whose device supports the supplied RAW language.</summary>
internal sealed class RawPrinterTransport : IPrinterTransport
{
    private readonly string printer;

    /// <summary>Lists printer names registered on the workstation.</summary>
    public static IReadOnlyList<string> ListPrinters() => PrinterSettings.InstalledPrinters.Cast<string>()
        .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Creates a raw printer transport for the selected printer.</summary>
    public RawPrinterTransport(string printer)
    {
        if (string.IsNullOrWhiteSpace(printer) || !ListPrinters().Contains(printer, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Select an installed printer queue.", nameof(printer));
        this.printer = printer;
    }

    /// <summary>Writes the provided diagnostic payload to the selected printer.</summary>
    public Task WriteAsync(ReadOnlyMemory<byte> payload, CancellationToken ct = default)
    {
        if (payload.IsEmpty || payload.Length > 8192) throw new ArgumentException("Invalid diagnostic payload.", nameof(payload));
        var bytes = payload.ToArray();
        return Task.Run(() => Send(bytes, ct), ct);
    }

    private void Send(byte[] bytes, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!OpenPrinter(printer, out var handle, IntPtr.Zero)) ThrowLastError();
        var started = false;
        try
        {
            var info = new DocInfo { Name = "RetailOS - prueba de impresion", DataType = "RAW" };
            var job = StartDocPrinter(handle, 1, ref info);
            if (job == 0) ThrowLastError();
            started = true;
            if (!StartPagePrinter(handle)) ThrowLastError();
            if (!WritePrinter(handle, bytes, (uint)bytes.Length, out var written)) ThrowLastError();
            if (written != bytes.Length) throw new IOException("The spooler did not accept the complete diagnostic payload.");
            if (!EndPagePrinter(handle)) ThrowLastError();
            if (!EndDocPrinter(handle)) ThrowLastError();
            started = false;
        }
        finally
        {
            // Do not retry automatically: an uncertain job might already have reached the printer.
            if (started) _ = AbortPrinter(handle);
            _ = ClosePrinter(handle);
        }
    }

    private static void ThrowLastError() => throw new Win32Exception(Marshal.GetLastWin32Error());

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DocInfo
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        [MarshalAs(UnmanagedType.LPWStr)] public string? OutputFile;
        [MarshalAs(UnmanagedType.LPWStr)] public string DataType;
    }

    [DllImport("winspool.drv", EntryPoint = "OpenPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenPrinter(string name, out IntPtr handle, IntPtr defaults);
    [DllImport("winspool.drv", EntryPoint = "StartDocPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint StartDocPrinter(IntPtr handle, uint level, ref DocInfo info);
    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StartPagePrinter(IntPtr handle);
    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrinter(IntPtr handle, byte[] data, uint count, out uint written);
    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EndPagePrinter(IntPtr handle);
    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EndDocPrinter(IntPtr handle);
    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AbortPrinter(IntPtr handle);
    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClosePrinter(IntPtr handle);
}
