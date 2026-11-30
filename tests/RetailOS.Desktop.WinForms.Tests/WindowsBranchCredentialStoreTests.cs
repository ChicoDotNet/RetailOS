using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Identity;
using RetailOS.Desktop.WinForms.Branch;

namespace RetailOS.Desktop.WinForms.Tests;

[TestClass]
public sealed class WindowsBranchCredentialStoreTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-credential-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes encrypted synthetic credential files.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    /// <summary>Round-trips terminal credentials while ensuring the persisted bytes do not contain the plaintext secret.</summary>
    [TestMethod]
    public void SaveLoadAndClearProtectSecretForCurrentWindowsUser()
    {
        var path = Path.Combine(folder, "branch-credential.bin");
        var store = new WindowsBranchCredentialStore(path);
        var value = new BranchStoredCredential(new Uri("https://branch.example.test:7443/"),
            new TerminalCredential(Guid.NewGuid(), Guid.NewGuid(), new string('A', 64)));
        store.Save(value);
        var raw = File.ReadAllBytes(path);
        Assert.IsFalse(System.Text.Encoding.UTF8.GetString(raw).Contains(value.Credential.Secret, StringComparison.Ordinal));
        Assert.AreEqual(value, store.Load());
        store.Clear();
        Assert.IsNull(store.Load());
    }

    /// <summary>Rejects corrupted encrypted terminal credential data rather than silently falling back to an insecure state.</summary>
    [TestMethod]
    public void CorruptedCredentialFailsClosed()
    {
        var path = Path.Combine(folder, "branch-credential.bin");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(path, [1, 2, 3, 4]);
        var store = new WindowsBranchCredentialStore(path);
        Assert.ThrowsException<InvalidDataException>(() => store.Load());
    }
}
