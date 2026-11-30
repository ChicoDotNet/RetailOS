using RetailOS.Persistence.Local.Backup;

if (args is ["verify", var directory])
{
    var valid = LocalBackup.Verify(directory);
    Console.WriteLine(valid ? "Backup verified." : "Backup could not be verified.");
    return valid ? 0 : 1;
}
if (args is not ["create-offline", var data, var target])
{
    Console.Error.WriteLine("Usage: create-offline <data directory> <new backup directory> | verify <backup directory>");
    return 2;
}
try
{
    if (System.Diagnostics.Process.GetProcesses().Any(p =>
    {
        using (p) return p.ProcessName.StartsWith("RetailOS.Desktop.", StringComparison.OrdinalIgnoreCase);
    }))
    {
        Console.Error.WriteLine("Close all RetailOS desktop processes before backup.");
        return 3;
    }
    var backup = LocalBackup.CreateOffline(data, target);
    Console.WriteLine($"Verified backup: {backup.Files.Count} databases. Protect this unencrypted snapshot.");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Backup not confirmed: {ex.GetType().Name}. Do not overwrite the source data.");
    return 1;
}
