using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Identity;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class IdentityFeedbackTests
{
    /// <summary>Verifies: Successful Login Requires An Authorized Session.</summary>
    [TestMethod]
    public void SuccessfulLoginRequiresAnAuthorizedSession()
    {
        Assert.AreEqual(IdentityNoticeKind.Success, IdentityFeedback.Login(LoginStatus.Success, true).Kind);
        Assert.AreEqual(IdentityNoticeKind.Error, IdentityFeedback.Login(LoginStatus.Success, false).Kind);
        Assert.AreEqual(IdentityNoticeKind.Warning, IdentityFeedback.Login(LoginStatus.Rejected, false).Kind);
        Assert.AreEqual(IdentityNoticeKind.Warning, IdentityFeedback.Login(LoginStatus.Locked, false).Kind);
        Assert.AreEqual(IdentityNoticeKind.Error, IdentityFeedback.Login(LoginStatus.NotProvisioned, false).Kind);
    }

    /// <summary>Verifies: Provisioning Success Requires Read Back.</summary>
    [TestMethod]
    public void ProvisioningSuccessRequiresReadBack()
    {
        Assert.AreEqual(IdentityNoticeKind.Success, IdentityFeedback.Provision(true, true).Kind);
        Assert.AreEqual(IdentityNoticeKind.Error, IdentityFeedback.Provision(true, false).Kind);
        Assert.AreEqual(IdentityNoticeKind.Warning, IdentityFeedback.Provision(false, true).Kind);
        Assert.AreEqual(IdentityNoticeKind.Error, IdentityFeedback.Provision(false, false).Kind);
    }

    /// <summary>Verifies: Invalid Credentials Never Appear In Feedback.</summary>
    [TestMethod]
    public void InvalidCredentialsNeverAppearInFeedback()
    {
        var notice = IdentityFeedback.Validation(new ArgumentException("synthetic secret", "password"));
        Assert.AreEqual(IdentityNoticeKind.Warning, notice.Kind);
        StringAssert.Contains(notice.Message, "15");
        Assert.IsFalse(notice.Message.Contains("synthetic secret", StringComparison.Ordinal));
        Assert.AreEqual(IdentityNoticeKind.Warning, IdentityFeedback.Validation(new ArgumentException("synthetic", "username")).Kind);
    }
}
