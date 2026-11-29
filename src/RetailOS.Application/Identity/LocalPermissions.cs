namespace RetailOS.Application.Identity;

public enum LocalRole { Owner = 1, Manager = 2, Cashier = 3 }
public enum LocalPermission { ConfigureBranch = 1, ManageIdentity, ReadCatalog, ManageCatalog, OpenRegister, Checkout, ApproveReturn, ViewReports, RecordInventory, SyncAdministration }

public static class LocalPermissions
{
    public static bool Allows(LocalRole role, LocalPermission permission) => throw new NotImplementedException("I06 RED");
}
