using System.Security.Cryptography;
using RetailOS.Application.Plugins;
using RetailOS.Domain.Plugins;
using RetailOS.Persistence.Local.Plugins;

try
{
    // Publisher keys are provisioned out of band. No default trust or private key in the repository.
    if (args is ["normalize-public-key", var inputKey, var outputKey])
    {
        var pem = File.ReadAllText(inputKey).Trim();
        if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal) ||
            !pem.EndsWith("-----END PUBLIC KEY-----", StringComparison.Ordinal) ||
            pem.Contains("PRIVATE KEY", StringComparison.Ordinal))
            throw new InvalidDataException("Expected SPKI public key only.");
        using var key = RSA.Create();
        key.ImportFromPem(pem);
        if (key.KeySize < 2048) throw new InvalidDataException("Publisher RSA key is too small.");
        using var output = new FileStream(outputKey, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(output);
        writer.Write(key.ExportSubjectPublicKeyInfoPem());
        return 0;
    }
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
    if (args is ["install-all", var publicPem, var coreText, var packageDirectory, var targetCache])
    {
        var store = new LocalIndustryPackageStore(targetCache, File.ReadAllText(publicPem), Version.Parse(coreText));
        foreach (var module in MexicanIndustryCatalog.Modules)
        {
            var file = Path.Combine(packageDirectory, module.Id + ".retailplugin");
            var bytes = ReadPackage(file);
            // Authenticate identity before writing; a swapped file must not install under a different module.
            using var key = RSA.Create();
            key.ImportFromPem(File.ReadAllText(publicPem));
            if (IndustryPackageCodec.Verify(bytes, key, Version.Parse(coreText)).ModuleId != module.Id)
                throw new InvalidDataException("Package file/module mismatch.");
            var result = store.Install(bytes);
            if (result is not (IndustryPackageInstallStatus.Installed or IndustryPackageInstallStatus.AlreadyInstalled))
                throw new InvalidDataException("Package version conflict.");
        }
        Console.WriteLine("All 70 packages verified and installed individually.");
        return 0;
    }
    if (args is ["install", var publicKeyFile, var core, var packageFile, var cache])
    {
        var bytes = ReadPackage(packageFile);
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
    Console.Error.WriteLine("Usage: normalize-public-key <input> <new-output> | build <private-key.pem> <version> <min-core> <new-output-dir> | install <public-key.pem> <core> <package> <cache-dir> | install-all <public-key.pem> <core> <package-dir> <cache-dir> | inspect <public-key.pem> <core> <module> <cache-dir>");
    return 2;
}
catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is CryptographicException || ex is UnauthorizedAccessException || ex is FormatException || ex is OverflowException)
{
    Console.Error.WriteLine($"Package operation failed ({ex.GetType().Name}). Check trusted key, version, permissions and package data.");
    return 1;
}

static byte[] ReadPackage(string file)
{
    using var stream = File.OpenRead(file);
    if (stream.Length <= 0 || stream.Length > IndustryPackageCodec.MaxEnvelopeBytes)
        throw new InvalidDataException("Invalid package size.");
    var bytes = new byte[checked((int)stream.Length)];
    stream.ReadExactly(bytes);
    if (stream.ReadByte() != -1) throw new InvalidDataException("Package changed during read.");
    return bytes;
}
