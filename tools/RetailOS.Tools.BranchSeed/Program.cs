using System.Text.Json;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: BranchSeed <new-or-empty-data-directory>");
    return 2;
}
const string password = "synthetic branch ci passphrase";
const string username = "owner";
const string sku = "SYN-1";
var root = Path.GetFullPath(args[0]);
Directory.CreateDirectory(root);
var identity = new LocalIdentityStore(Path.Combine(root, "identity.db"));
await identity.InitializeAsync();
if (await identity.GetInstallationAsync() is null &&
    !await identity.ProvisionAsync(new("Empresa sintética", "Sucursal CI", username, password)))
    throw new InvalidOperationException("Synthetic branch provisioning failed.");
var session = (await identity.LoginAsync(username, password)).Session
    ?? throw new InvalidOperationException("Synthetic owner login failed.");
var store = new LocalStore(Path.Combine(root, "store.db"));
await store.InitializeAsync();
var import = new CatalogImportService(identity, new LocalCatalogImport(store));
var created = await import.CreateQuickAsync(session.Token,
    new(sku, "Producto sintético", "Demo", "pza", 10m, 25m, false, 5m));
if (created.Status is not (CatalogStatus.Success or CatalogStatus.Duplicate))
    throw new InvalidOperationException("Synthetic catalog seed failed.");
var pairing = await identity.CreateTerminalPairingAsync(session.Token, "CAJA-01", "Terminal CI")
    ?? throw new InvalidOperationException("Synthetic pairing seed failed.");
Console.WriteLine(JsonSerializer.Serialize(new { pairing.Code, username, password, sku }));
return 0;
