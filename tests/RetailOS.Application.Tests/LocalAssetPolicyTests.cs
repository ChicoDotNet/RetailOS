using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Hybrid;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class LocalAssetPolicyTests
{
    /// <summary>Verifies: Allows Only Known Local Files.</summary>
    [TestMethod]
    public void AllowsOnlyKnownLocalFiles()
    {
        foreach (var path in new[] { "/preview/index.html", "/preview/preview.js", "/preview/preview.css", "/tokens.json" })
            Assert.IsTrue(LocalAssetPolicy.IsAllowed("https://retailos.local" + path));
    }

    /// <summary>Verifies: Rejects External Or Unexpected Requests.</summary>
    [TestMethod]
    public void RejectsExternalOrUnexpectedRequests()
    {
        foreach (var uri in new string?[] { null, "", "file:///C:/secret", "https://retailos.local.evil/preview/index.html",
            "http://retailos.local/preview/index.html", "https://retailos.local:444/preview/index.html",
            "https://user@retailos.local/preview/index.html", "https://retailos.local/secret.json",
            "https://retailos.local/preview/index.html?redirect=evil", "data:text/html,hello", "https://example.com/" })
            Assert.IsFalse(LocalAssetPolicy.IsAllowed(uri), uri);
    }
}
