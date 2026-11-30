using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Identity;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class LocalIdentityTests
{
    private const string Password = "synthetic correct horse battery";

    /// <summary>Verifies: Password Hashes Are Salted And Never Plaintext.</summary>
    [TestMethod]
    public void PasswordHashesAreSaltedAndNeverPlaintext()
    {
        var hasher = new LocalPasswordHasher();
        var first = hasher.Hash(Password);
        var second = hasher.Hash(Password);
        Assert.AreNotEqual(first, second);
        Assert.IsFalse(first.Contains(Password, StringComparison.Ordinal));
        Assert.IsTrue(hasher.Verify(first, Password));
        Assert.IsTrue(hasher.Verify(second, Password));
        Assert.IsFalse(hasher.Verify(first, Password + "!"));
    }

    /// <summary>Verifies: Password Policy Rejects Short Long Whitespace And Null.</summary>
    [TestMethod]
    public void PasswordPolicyRejectsShortLongWhitespaceAndNull()
    {
        var hasher = new LocalPasswordHasher();
        Assert.ThrowsException<ArgumentException>(() => hasher.Hash("too short"));
        Assert.ThrowsException<ArgumentException>(() => hasher.Hash(new string('a', 129)));
        Assert.ThrowsException<ArgumentException>(() => hasher.Hash(new string(' ', 20)));
        Assert.ThrowsException<ArgumentNullException>(() => hasher.Hash(null!));
        Assert.IsFalse(hasher.Verify(null, Password));
        Assert.IsFalse(hasher.Verify("not base64", Password));
        Assert.IsFalse(hasher.Verify(hasher.Hash(Password), null));
    }

    /// <summary>Verifies: Cashier Cannot Manage Catalog Identity Or Sync.</summary>
    [TestMethod]
    public void CashierCannotManageCatalogIdentityOrSync()
    {
        Assert.IsTrue(LocalPermissions.Allows(LocalRole.Cashier, LocalPermission.Checkout));
        Assert.IsTrue(LocalPermissions.Allows(LocalRole.Cashier, LocalPermission.ReadCatalog));
        Assert.IsTrue(LocalPermissions.Allows(LocalRole.Cashier, LocalPermission.OpenRegister));
        foreach (var permission in new[] { LocalPermission.ManageIdentity, LocalPermission.ConfigureBranch,
            LocalPermission.ManageCatalog, LocalPermission.ApproveReturn, LocalPermission.ViewReports, LocalPermission.RecordInventory, LocalPermission.SyncAdministration })
            Assert.IsFalse(LocalPermissions.Allows(LocalRole.Cashier, permission));
    }

    /// <summary>Verifies: Manager Can Operate But Not Configure Identity Or Synchronization.</summary>
    [TestMethod]
    public void ManagerCanOperateButNotConfigureIdentityOrSynchronization()
    {
        foreach (var permission in new[] { LocalPermission.ReadCatalog, LocalPermission.ManageCatalog,
            LocalPermission.OpenRegister, LocalPermission.Checkout, LocalPermission.ApproveReturn,
            LocalPermission.ViewReports, LocalPermission.RecordInventory })
            Assert.IsTrue(LocalPermissions.Allows(LocalRole.Manager, permission));
        foreach (var permission in new[] { LocalPermission.ManageIdentity, LocalPermission.ConfigureBranch, LocalPermission.SyncAdministration })
            Assert.IsFalse(LocalPermissions.Allows(LocalRole.Manager, permission));
    }

    /// <summary>Verifies: Owner Can Manage All Defined Permissions But Unknown Inputs Fail Closed.</summary>
    [TestMethod]
    public void OwnerCanManageAllDefinedPermissionsButUnknownInputsFailClosed()
    {
        foreach (var permission in Enum.GetValues<LocalPermission>())
            Assert.IsTrue(LocalPermissions.Allows(LocalRole.Owner, permission));
        Assert.IsFalse(LocalPermissions.Allows(LocalRole.Owner, (LocalPermission)999));
        Assert.IsFalse(LocalPermissions.Allows((LocalRole)999, LocalPermission.Checkout));
        Assert.IsFalse(LocalPermissions.Allows((LocalRole)0, LocalPermission.Checkout));
    }
}
