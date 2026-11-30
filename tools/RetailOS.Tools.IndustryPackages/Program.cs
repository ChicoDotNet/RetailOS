using System.Security.Cryptography;
using RetailOS.Application.Plugins;
using RetailOS.Domain.Plugins;
using RetailOS.Persistence.Local.Plugins;

try
{
    // Publisher keys are provisioned out of band. No default trust or private key in the repository.
    if (args is ["build", var privateKeyFile, var version, var minCore, var destination])
    {
        using var signer = RSA.Create();
        signer.ImportFromPem(File.ReadAllText(privateKeyFile));
        var output = Path.GetFullPath(destination);
        if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Output must be a new directory.");
        Directory.CreateDirectory(output);
        foreach (var module in MexicanIndustryCatalog.Modules)
        {
            var products = MexicanIndustryCatalog.SelectProducts([module.Id]);
            var bytes = IndustryPackageCodec.Sign(new(1, module.Id, version, minCore, products), signer);
            File.WriteAllBytes(Path.Combine(output, module.Id + ".retailplugin"), bytes);
        }
        Console.WriteLine($"Built {MexicanIndustryCatalog.Modules.Count} signed packages. Empty catalogs are descriptors only.");
        return 0;
    }
    if (args is ["install", var publicKeyFile, var core, var packageFile, var cache])
    {
        using var stream = File.OpenRead(packageFile);
        if (stream.Length <= 0 || stream.Length > IndustryPackageCodec.MaxEnvelopeBytes)
            throw new InvalidDataException("Invalid package size.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new InvalidDataException("Package changed during read.");
        var store = new LocalIndustryPackageStore(cache, File.ReadAllText(publicKeyFile), Version.Parse(core));
        var result = store.Install(bytes);
        Console.WriteLine(result);
        return result is IndustryPackageInstallStatus.Installed or IndustryPackageInstallStatus.AlreadyInstalled ? 0 : 1;
    }
    if (args is ["inspect", var keyFile, var coreVersion, var moduleId, var directory])
    {
        var store = new LocalIndustryPackageStore(directory, File.ReadAllText(keyFile), Version.Parse(coreVersion));
        var manifest = store.Read(moduleId);
        if (manifest is null) { Console.WriteLine("Not installed."); return 1; }
        Console.WriteLine($"{manifest.ModuleId} {manifest.Version}: {manifest.Products.Count} templates.");
        return 0;
    }
    Console.Error.WriteLine("Usage: build <private-key.pem> <version> <min-core> <new-output-dir> | install <public-key.pem> <core> <package> <cache-dir> | inspect <public-key.pem> <core> <module> <cache-dir>");
    return 2;
}
catch (Exception ex) when (ex is IOException or ArgumentException or CryptographicException or UnauthorizedAccessException or FormatException or OverflowException)
{
    Console.Error.WriteLine($"Package operation failed ({ex.GetType().Name}). Check trusted key, version, permissions and package data.");
    return 1;
}
