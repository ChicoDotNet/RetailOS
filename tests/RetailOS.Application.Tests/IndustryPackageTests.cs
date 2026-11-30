using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Plugins;
using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class IndustryPackageTests
{
    private static IndustryPackageManifest Manifest(string version = "1.0.0") =>
        new(1, "butchery", version, "1.0.0", [new("mx.generic.beef-steak", "Bistec de res", "kg")]);

    /// <summary>Verifies trusted packages round-trip with exact identity and rejects a different signing key.</summary>
    [TestMethod]
    public void SignedPackageRequiresTrustedKey()
    {
        using var signer = RSA.Create(2048);
        using var untrusted = RSA.Create(2048);
        var bytes = IndustryPackageCodec.Sign(Manifest(), signer);
        var package = IndustryPackageCodec.Verify(bytes, signer, new Version(1, 0, 0));
        Assert.AreEqual("butchery", package.ModuleId);
        Assert.AreEqual("mx.generic.beef-steak", package.Products.Single().Id);
        Assert.ThrowsException<InvalidDataException>(() => IndustryPackageCodec.Verify(bytes, untrusted, new Version(1, 0, 0)));
    }

    /// <summary>Rejects altered envelopes, unknown modules, invalid product data and incompatible core versions.</summary>
    [TestMethod]
    public void InvalidPackagesFailClosed()
    {
        using var signer = RSA.Create(2048);
        var bytes = IndustryPackageCodec.Sign(Manifest(), signer);
        Assert.ThrowsException<InvalidDataException>(() => IndustryPackageCodec.Verify(bytes, signer, new Version(0, 9, 0)));
        var altered = System.Text.Json.Nodes.JsonNode.Parse(bytes)!.AsObject();
        altered["payload"] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("{}"));
        Assert.ThrowsException<InvalidDataException>(() => IndustryPackageCodec.Verify(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(altered), signer, new Version(1, 0, 0)));
        Assert.ThrowsException<InvalidDataException>(() => IndustryPackageCodec.Sign(Manifest() with { ModuleId = "../bad" }, signer));
        Assert.ThrowsException<InvalidDataException>(() => IndustryPackageCodec.Sign(Manifest() with { Products = [new("mx.generic.bad", "Invalid", "fake")] }, signer));
        Assert.ThrowsException<InvalidDataException>(() => IndustryPackageCodec.Sign(Manifest("01.0.0"), signer));
        Assert.ThrowsException<InvalidDataException>(() => IndustryPackageCodec.Sign(Manifest() with { Products = [new("mx.generic.same", "Uno", "kg"), new("mx.generic.same", "Dos", "kg")] }, signer));
    }
}
