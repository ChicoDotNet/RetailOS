namespace RetailOS.Application.Hardware;

public interface IPrinterTransport
{
    Task WriteAsync(ReadOnlyMemory<byte> payload, CancellationToken ct = default);
}

public static class PrinterDiagnostics
{
    public static byte[] Build(string station, int columns = 32) => throw new NotImplementedException("I10 RED");
    public static Task PrintAsync(IPrinterTransport transport, string station, int columns = 32, CancellationToken ct = default)
        => throw new NotImplementedException("I10 RED");
}
