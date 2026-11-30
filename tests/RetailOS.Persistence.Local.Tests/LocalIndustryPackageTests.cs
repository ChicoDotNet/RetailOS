using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Plugins;
using RetailOS.Persistence.Local.Plugins;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalIndustryPackageTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-packages-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes the isolated package cache.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private static byte[] Package(RSA signer, string version, string name = "Bistec") =>
        IndustryPackageCodec.Sign(new(1, "butchery", version, "1.0.0", [new("mx.generic.beef-steak", name, "kg")]), signer);

    /// <summary>Verifies persistent installs, idempotent retries and rejection of older or conflicting versions.</summary>
    [TestMethod]
    public void InstallRetainsAuthenticatedVersionAcrossReopen()
    {
        using var signer = RSA.Create(2048);
        var key = signer.ExportSubjectPublicKeyInfoPem();
        var store = new LocalIndustryPackageStore(folder, key, new Version(1, 0, 0));
        var first = Package(signer, "1.0.0");
        Assert.AreEqual(IndustryPackageInstallStatus.Installed, store.Install(first));
        Assert.AreEqual(IndustryPackageInstallStatus.AlreadyInstalled, store.Install(Package(signer, "1.0.0")));
        Assert.AreEqual(IndustryPackageInstallStatus.VersionConflict, store.Install(Package(signer, "1.0.0", "Otro")));
        Assert.AreEqual(IndustryPackageInstallStatus.Installed, store.Install(Package(signer, "1.1.0")));
        Assert.AreEqual(IndustryPackageInstallStatus.DowngradeRejected, store.Install(first));
        var reopened = new LocalIndustryPackageStore(folder, key, new Version(1, 0, 0));
        Assert.AreEqual("1.1.0", reopened.Read("butchery")!.Version);
        Assert.IsNull(reopened.Read("dairy"));
    }

    /// <summary>Ensures untrusted and damaged packages cannot replace an authenticated installation.</summary>
    [TestMethod]
    public void InvalidUpdateDoesNotChangeCurrentPackage()
    {
        using var signer = RSA.Create(2048);
        using var unknown = RSA.Create(2048);
        var store = new LocalIndustryPackageStore(folder, signer.ExportSubjectPublicKeyInfoPem(), new Version(1, 0, 0));
        Assert.AreEqual(IndustryPackageInstallStatus.Installed, store.Install(Package(signer, "1.0.0")));
        Assert.ThrowsException<InvalidDataException>(() => store.Install(Package(unknown, "2.0.0")));
        Assert.ThrowsException<InvalidDataException>(() => store.Read("../data"));
        Assert.ThrowsException<InvalidDataException>(() => store.Install(Package(signer, "2.0.0"), "dairy"));
        Assert.AreEqual("1.0.0", store.Read("butchery")!.Version);
    }
}
