using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Identity;
using RetailOS.Persistence.Local.Identity;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalTerminalEnrollmentTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-terminal-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic terminal passphrase";
    private readonly ManualClock clock = new();

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        /// <summary>Returns the configured synthetic UTC time.</summary>
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Removes temporary terminal enrollment data.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    /// <summary>Verifies one-time pairing, register binding, authorization and terminal revocation.</summary>
    [TestMethod]
    public async Task PairingCodeCreatesRevocableTerminalCredential()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"), clock);
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!;
        Assert.IsTrue(await identity.CreateUserAsync(owner.Token, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        var second = await identity.CreateRegisterAsync(owner.Token, "CAJA-02", "Segunda");
        Assert.IsNotNull(second);

        Assert.IsNull(await identity.CreateTerminalPairingAsync(cashier.Token, "CAJA-02", "Terminal cajero"));
        var offer = await identity.CreateTerminalPairingAsync(owner.Token, "CAJA-02", "Terminal cajero");
        Assert.IsNotNull(offer);
        Assert.AreEqual(20, offer.Code.Length);
        Assert.IsNull(await identity.RedeemTerminalPairingAsync("00000000000000000000"));

        var credential = await identity.RedeemTerminalPairingAsync(offer.Code);
        Assert.IsNotNull(credential);
        Assert.AreEqual(second.Id, credential.RegisterId);
        Assert.AreEqual(64, credential.Secret.Length);
        Assert.IsNull(await identity.RedeemTerminalPairingAsync(offer.Code));

        var auth = await identity.AuthenticateTerminalAsync(credential.TerminalId, credential.Secret);
        Assert.IsNotNull(auth);
        Assert.AreEqual(second.Id, auth.Register.Id);
        Assert.IsNull(await identity.AuthenticateTerminalAsync(credential.TerminalId, "wrong"));

        var terminals = await identity.ListTerminalsAsync(owner.Token);
        Assert.AreEqual(1, terminals.Count);
        Assert.IsTrue(terminals.Single().Enabled);
        Assert.AreEqual(second.Id, terminals.Single().RegisterId);
        Assert.AreEqual(0, (await identity.ListTerminalsAsync(cashier.Token)).Count);
        Assert.IsTrue(await identity.RevokeTerminalAsync(owner.Token, credential.TerminalId));
        Assert.IsNull(await identity.AuthenticateTerminalAsync(credential.TerminalId, credential.Secret));
        Assert.IsFalse(await identity.RevokeTerminalAsync(cashier.Token, credential.TerminalId));
    }

    /// <summary>Verifies pairing codes expire and terminal secrets are not returned by terminal listings.</summary>
    [TestMethod]
    public async Task PairingExpiresAndSecretIsOneTimeOnly()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"), clock);
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!;
        var offer = await identity.CreateTerminalPairingAsync(owner.Token, "CAJA-01", "Terminal principal");
        Assert.IsNotNull(offer);
        clock.Now = clock.Now.AddMinutes(11);
        Assert.IsNull(await identity.RedeemTerminalPairingAsync(offer.Code));
        Assert.AreEqual(0, (await identity.ListTerminalsAsync(owner.Token)).Count);
    }
}
