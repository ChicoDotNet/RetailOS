using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Sales;
using RetailOS.Desktop.WinForms.Branch;

namespace RetailOS.Desktop.WinForms.Tests;

[TestClass]
public sealed class JournaledBranchCheckoutTests
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "RetailOS-journal-checkout-" + Guid.NewGuid().ToString("N"));
    private sealed class FakeCheckout(Func<CheckoutCommand, Task<CheckoutResult>> handler) : IPosCheckoutBackend
    {
        /// <inheritdoc/>
        public Task<CheckoutResult> CommitAsync(CheckoutCommand command, CancellationToken ct = default) => handler(command);
    }

    /// <summary>Removes encrypted synthetic pending sale records.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }

    /// <summary>Ensures that a pending ID is written before the server request and removed after confirmation.</summary>
    [TestMethod]
    public async Task CheckoutWritesAheadAndRemovesAfterDefinitiveCommit()
    {
        var journal = new WindowsPendingSaleStore(directory);
        var endpoint = new Uri("https://branch.example.test/");
        var terminal = Guid.NewGuid();
        var register = Guid.NewGuid();
        var command = new CheckoutCommand(Guid.NewGuid(), Guid.NewGuid(), [], 25m);
        var backend = new JournaledBranchCheckoutBackend(new FakeCheckout(cmd =>
        {
            Assert.AreEqual(command.SaleId, cmd.SaleId);
            Assert.AreEqual(command.SaleId, journal.List(endpoint, terminal, "owner").Single().SaleId);
            return Task.FromResult(new CheckoutResult(CheckoutStatus.Success));
        }), journal, endpoint, terminal, register, "owner");
        Assert.AreEqual(CheckoutStatus.Success, (await backend.CommitAsync(command)).Status);
        Assert.AreEqual(0, journal.List(endpoint, terminal, "owner").Count);
    }

    /// <summary>Preserves the encrypted identifier when HTTP fails or denies, permitting later receipt lookup.</summary>
    [TestMethod]
    public async Task UnknownResultSurvivesExceptionAndRestarts()
    {
        var journal = new WindowsPendingSaleStore(directory);
        var endpoint = new Uri("https://branch.example.test/");
        var terminal = Guid.NewGuid();
        var register = Guid.NewGuid();
        var cmd = new CheckoutCommand(Guid.NewGuid(), Guid.NewGuid(), [], 40m);
        var failing = new JournaledBranchCheckoutBackend(new FakeCheckout(_ =>
            throw new HttpRequestException("Synthetic dropped connection.")),
            journal, endpoint, terminal, register, "cashier");
        await Assert.ThrowsExceptionAsync<HttpRequestException>(() => failing.CommitAsync(cmd));
        var recovered = new WindowsPendingSaleStore(directory);
        Assert.AreEqual(cmd.SaleId, recovered.List(endpoint, terminal, "cashier").Single().SaleId);
        var denied = new JournaledBranchCheckoutBackend(new FakeCheckout(_ =>
            Task.FromResult(new CheckoutResult(CheckoutStatus.Denied))),
            recovered, endpoint, terminal, register, "cashier");
        Assert.AreEqual(CheckoutStatus.Denied, (await denied.CommitAsync(cmd)).Status);
        Assert.AreEqual(1, recovered.List(endpoint, terminal, "cashier").Count);
        var success = new JournaledBranchCheckoutBackend(new FakeCheckout(_ =>
            Task.FromResult(new CheckoutResult(CheckoutStatus.AlreadyRecorded))),
            recovered, endpoint, terminal, register, "cashier");
        Assert.AreEqual(CheckoutStatus.AlreadyRecorded, (await success.CommitAsync(cmd)).Status);
        Assert.AreEqual(0, recovered.List(endpoint, terminal, "cashier").Count);
    }
}
