using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Desktop.WinForms.Branch;

namespace RetailOS.Desktop.WinForms.Tests;

[TestClass]
public sealed class WindowsPendingSaleStoreTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-reconcile-" + Guid.NewGuid().ToString("N"));

    /// <summary>Deletes encrypted synthetic files created for test isolation.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    /// <summary>Persists an uncertain folio before sending, survives restart and filters by user, terminal and branch endpoint.</summary>
    [TestMethod]
    public void PendingSaleReferenceSurvivesRestartAndSupportsExactResolution()
    {
        var origin = new Uri("https://branch.example.test:7443/");
        var terminal = Guid.NewGuid();
        var reference = new PendingSaleReference(origin, terminal, Guid.NewGuid(), "Cashier",
            Guid.NewGuid(), DateTimeOffset.UtcNow);
        var journal = new WindowsPendingSaleStore(folder);
        journal.Record(reference);
        journal.Record(reference);
        journal.Record(reference with { CreatedAtUtc = reference.CreatedAtUtc.AddMinutes(5) });
        var raw = File.ReadAllBytes(Path.Combine(folder, reference.SaleId.ToString("N") + ".bin"));
        Assert.IsFalse(System.Text.Encoding.UTF8.GetString(raw).Contains("Cashier", StringComparison.Ordinal));
        var reopened = new WindowsPendingSaleStore(folder);
        var rows = reopened.List(origin, terminal, "cashier");
        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual(reference.SaleId, rows.Single().SaleId);
        Assert.AreEqual(0, reopened.List(origin, Guid.NewGuid(), "Cashier").Count);
        Assert.AreEqual(0, reopened.List(origin, terminal, "another-user").Count);
        Assert.AreEqual(0, reopened.List(new Uri("https://other.example.test/"), terminal, "Cashier").Count);
        journal.Remove(reference.SaleId);
        Assert.AreEqual(0, reopened.List(origin, terminal, "Cashier").Count);
    }

    /// <summary>Rejects a changed payload for the same folio and damaged ciphertext instead of silently discarding pending work.</summary>
    [TestMethod]
    public void PendingSaleReferenceIsImmutableAndCorruptionFailsClosed()
    {
        var reference = new PendingSaleReference(new Uri("https://branch.example.test/"),
            Guid.NewGuid(), Guid.NewGuid(), "cashier", Guid.NewGuid(), DateTimeOffset.UtcNow);
        var journal = new WindowsPendingSaleStore(folder);
        journal.Record(reference);
        Assert.ThrowsException<InvalidDataException>(() => journal.Record(reference with { Username = "someone-else" }));
        var file = Path.Combine(folder, reference.SaleId.ToString("N") + ".bin");
        File.WriteAllBytes(file, [1, 2, 3, 4]);
        Assert.ThrowsException<InvalidDataException>(() => journal.List(reference.Endpoint, reference.TerminalId, reference.Username));
    }
}
