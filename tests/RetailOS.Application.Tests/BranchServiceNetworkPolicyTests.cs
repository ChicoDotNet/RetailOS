using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.BranchService;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class BranchServiceNetworkPolicyTests
{
    /// <summary>Allows loopback development bindings and requires explicit HTTPS opt-in for LAN bindings.</summary>
    [TestMethod]
    public void BindingPolicyFailsClosed()
    {
        Assert.AreEqual("http://127.0.0.1:5187/", BranchServiceNetworkPolicy.Validate("http://127.0.0.1:5187", false).AbsoluteUri);
        Assert.AreEqual("http://localhost:5187/", BranchServiceNetworkPolicy.Validate("http://localhost:5187", false).AbsoluteUri);
        Assert.ThrowsException<InvalidOperationException>(() => BranchServiceNetworkPolicy.Validate("http://0.0.0.0:5187", true));
        Assert.ThrowsException<InvalidOperationException>(() => BranchServiceNetworkPolicy.Validate("https://0.0.0.0:7443", false));
        Assert.AreEqual("https://0.0.0.0:7443/", BranchServiceNetworkPolicy.Validate("https://0.0.0.0:7443", true).AbsoluteUri);
        Assert.ThrowsException<InvalidOperationException>(() => BranchServiceNetworkPolicy.Validate("https://user@example.test:7443", true));
        Assert.ThrowsException<InvalidOperationException>(() => BranchServiceNetworkPolicy.Validate("https://example.test:7443/path", true));
    }
}
