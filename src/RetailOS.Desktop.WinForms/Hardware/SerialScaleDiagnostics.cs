using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using RetailOS.Application.Hardware;

namespace RetailOS.Desktop.WinForms.Hardware;

/// <summary>One diagnostic read on an explicitly selected COM port; never writes to the scale.</summary>
internal static class SerialScaleDiagnostics
{
    /// <summary>Lists serial ports available on the workstation.</summary>
    public static IReadOnlyList<string> ListPorts() => SerialPort.GetPortNames()
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Reads and validates a serial scale frame using the specified port configuration.</summary>
    public static Task<ScaleFrame> ReadAsync(string portName, int baudRate, decimal capacityKg, CancellationToken ct = default)
    {
        if (!ListPorts().Contains(portName, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("The selected COM port is not available.", nameof(portName));
        if (baudRate is not (1200 or 2400 or 4800 or 9600 or 19200 or 38400 or 57600 or 115200))
            throw new ArgumentOutOfRangeException(nameof(baudRate));
        var capture = new ScaleCapture(capacityKg);
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            using var port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
            { Handshake = Handshake.None, DtrEnable = false, RtsEnable = false, ReadTimeout = 150 };
            port.Open();
            var start = Stopwatch.StartNew();
            var buffer = new List<byte>(64);
            while (start.Elapsed < TimeSpan.FromSeconds(3))
            {
                ct.ThrowIfCancellationRequested();
                int next;
                try { next = port.ReadByte(); }
                catch (TimeoutException) { continue; }
                if (next is < 0 or > 127) return new ScaleFrame(ScaleStatus.Invalid, null);
                if (next == '\n')
                {
                    if (buffer.Count == 0) continue;
                    var frame = capture.Observe(Encoding.ASCII.GetString(buffer.ToArray()));
                    if (frame.Status != ScaleStatus.StableNet) return frame;
                    var stable = capture.ReadStableWeight();
                    return stable is > 0 ? frame with { Kilograms = stable } : new ScaleFrame(ScaleStatus.Invalid, null);
                }
                if (buffer.Count >= 64) return new ScaleFrame(ScaleStatus.Invalid, null);
                buffer.Add((byte)next);
            }
            throw new TimeoutException("No complete frame was received within the read deadline.");
        }, ct);
    }
}
