namespace RetailOS.Application.Identity;

public enum LocalRole { Owner = 1, Manager = 2, Cashier = 3 }
public enum LocalPermission { ConfigureBranch = 1, ManageIdentity, ReadCatalog, ManageCatalog, OpenRegister, Checkout, ApproveReturn, ViewReports, RecordInventory, SyncAdministration, ManagePurchasing }

public static class LocalPermissions
{
    /// <summary>Checks whether a local role grants the requested permission.</summary>
    public static bool Allows(LocalRole role, LocalPermission permission)
    {
        if (!Enum.IsDefined(permission)) return false;
        return role switch
        {
            LocalRole.Owner => true,
            LocalRole.Manager => permission is LocalPermission.ReadCatalog or LocalPermission.ManageCatalog
                or LocalPermission.OpenRegister or LocalPermission.Checkout or LocalPermission.ApproveReturn
                or LocalPermission.ViewReports or LocalPermission.RecordInventory or LocalPermission.ManagePurchasing,
            LocalRole.Cashier => permission is LocalPermission.ReadCatalog or LocalPermission.OpenRegister or LocalPermission.Checkout,
            _ => false
        };
    }
}
