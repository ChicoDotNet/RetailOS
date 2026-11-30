using System.Globalization;
using System.Text;

namespace RetailOS.Application.Hardware;

public interface IPrinterTransport
{
    /// <summary>Writes raw diagnostic bytes to the printer transport.</summary>
    Task WriteAsync(ReadOnlyMemory<byte> payload, CancellationToken ct = default);
}

public static class PrinterDiagnostics
{
    /// <summary>Builds the diagnostic printer payload for the specified station and paper width.</summary>
    public static byte[] Build(string station, int columns = 32)
    {
        if (columns is not (32 or 48)) throw new ArgumentOutOfRangeException(nameof(columns));
        ArgumentException.ThrowIfNullOrWhiteSpace(station);
        if (station.Length > 128) throw new ArgumentException("Station name too long.", nameof(station));
        var clean = new StringBuilder();
        foreach (var ch in station.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            clean.Append(ch is >= ' ' and <= '~' ? ch : char.IsControl(ch) ? ' ' : '?');
        }
        var lines = new List<string> { "RETAILOS", "PRUEBA DE IMPRESION", "NO ES COMPROBANTE", new string('-', columns) };
        var value = clean.ToString().Trim();
        for (var i = 0; i < value.Length; i += columns)
            lines.Add(value.Substring(i, Math.Min(columns, value.Length - i)));
        lines.Add(new string('-', columns));
        lines.Add("Fin de prueba");
        // ESC @ initializes the printer; no drawer pulse, no cut and no data-driven control bytes.
        return new byte[] { 0x1B, 0x40 }.Concat(Encoding.ASCII.GetBytes(string.Join("\n", lines) + "\n\n")).ToArray();
    }

    /// <summary>Sends the diagnostic receipt to the supplied printer transport.</summary>
    public static Task PrintAsync(IPrinterTransport transport, string station, int columns = 32, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ct.ThrowIfCancellationRequested();
        return transport.WriteAsync(Build(station, columns), ct);
    }
}
