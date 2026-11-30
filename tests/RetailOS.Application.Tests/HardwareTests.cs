using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Hardware;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class HardwareTests
{
    private sealed class ManualClock : TimeProvider
    {
        public long Timestamp;
        public override long TimestampFrequency => 1000;
        /// <summary>Verifies: Get Timestamp.</summary>
        public override long GetTimestamp() => Timestamp;
    }

    /// <summary>Verifies: Parses Only Explicit Stable Net Protocol And Converts Grams.</summary>
    [TestMethod]
    public void ParsesOnlyExplicitStableNetProtocolAndConvertsGrams()
    {
        Assert.AreEqual(new ScaleFrame(ScaleStatus.StableNet, .750m), ScaleProtocol.Parse("ST,NT,+000.750kg\r\n"));
        Assert.AreEqual(new ScaleFrame(ScaleStatus.StableNet, .750m), ScaleProtocol.Parse("ST,NT,+750g"));
        Assert.AreEqual(ScaleStatus.Unstable, ScaleProtocol.Parse("US,NT,+0.750kg").Status);
        Assert.AreEqual(ScaleStatus.Unsupported, ScaleProtocol.Parse("ST,GS,+0.750kg").Status);
        Assert.AreEqual(ScaleStatus.Overload, ScaleProtocol.Parse("OL,NT,+0kg").Status);
        foreach (var input in new string?[] { null, "", "0.750", "ST,NT,-1kg", "ST,NT,+1lb", "ST,NT,+1,5kg", "ST,NT,+1kg\nST,NT,+2kg", new string('x', 100) })
            Assert.AreEqual(ScaleStatus.Invalid, ScaleProtocol.Parse(input).Status, input);
    }

    /// <summary>Verifies: Rejects Stale Zero Over Capacity And Unstable Readings.</summary>
    [TestMethod]
    public void RejectsStaleZeroOverCapacityAndUnstableReadings()
    {
        var clock = new ManualClock();
        var capture = new ScaleCapture(15m, clock, TimeSpan.FromSeconds(2));
        Assert.IsNull(capture.ReadStableWeight());
        Assert.AreEqual(ScaleStatus.StableNet, capture.Observe("ST,NT,+0.750kg").Status);
        Assert.AreEqual(.750m, capture.ReadStableWeight());
        clock.Timestamp = 2001;
        Assert.IsNull(capture.ReadStableWeight());
        capture.Observe("ST,NT,+1kg");
        Assert.AreEqual(1m, capture.ReadStableWeight());
        capture.Observe("US,NT,+1kg");
        Assert.IsNull(capture.ReadStableWeight());
        capture.Observe("ST,NT,+0kg");
        Assert.IsNull(capture.ReadStableWeight());
        Assert.AreEqual(ScaleStatus.Overload, capture.Observe("ST,NT,+16kg").Status);
        Assert.IsNull(capture.ReadStableWeight());
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new ScaleCapture(0m));
    }

    /// <summary>Verifies: Diagnostic Print Sanitizes Control Characters And Uses One Explicit Write.</summary>
    [TestMethod]
    public async Task DiagnosticPrintSanitizesControlCharactersAndUsesOneExplicitWrite()
    {
        var transport = new RecordingPrinter();
        await PrinterDiagnostics.PrintAsync(transport, "Carnicería\u001bp\u0000\nTepetates", 32);
        Assert.AreEqual(1, transport.Writes);
        var bytes = transport.Bytes!;
        CollectionAssert.AreEqual(new byte[] { 0x1B, 0x40 }, bytes.Take(2).ToArray());
        Assert.IsFalse(bytes.Skip(2).Any(x => x < 32 && x != 10));
        var text = Encoding.ASCII.GetString(bytes[2..]);
        StringAssert.Contains(text, "PRUEBA DE IMPRESION");
        StringAssert.Contains(text, "NO ES COMPROBANTE");
        StringAssert.Contains(text, "Carniceria");
        Assert.IsTrue(text.Split('\n').All(x => x.Length <= 32));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PrinterDiagnostics.Build("Demo", 20));
    }

    private sealed class RecordingPrinter : IPrinterTransport
    {
        public int Writes;
        public byte[]? Bytes;
        /// <summary>Captures printer output for assertions.</summary>
        public Task WriteAsync(ReadOnlyMemory<byte> payload, CancellationToken ct = default)
        { Writes++; Bytes = payload.ToArray(); return Task.CompletedTask; }
    }
}
