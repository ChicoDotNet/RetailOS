using System.Security.Cryptography;
using RetailOS.Application.Plugins;
using RetailOS.Domain.Plugins;

namespace RetailOS.Persistence.Local.Plugins;

/// <summary>Authenticated local data-only package cache. Does not activate modules or access a commercial database.</summary>
public sealed class LocalIndustryPackageStore(string directory, string trustedPublicKeyPem, Version coreVersion) : IIndustryPackageInstaller
{
    private readonly string root = Path.GetFullPath(directory);

    /// <summary>Authenticates and atomically installs an industry package; identical manifests are idempotent and lower versions are rejected.</summary>
    /// <exception cref="InvalidDataException">Package or previously installed package is invalid.</exception>
    /// <exception cref="IOException">The package cache is unavailable or another installation is in progress.</exception>
    public IndustryPackageInstallStatus Install(ReadOnlySpan<byte> bytes, string? expectedModuleId = null)
    {
        // Snapshot caller-owned bytes to prevent changes between verification and persistence.
        if (bytes.Length > IndustryPackageCodec.MaxEnvelopeBytes) throw new InvalidDataException("Package too large.");
        var snapshot = bytes.ToArray();
        using var key = CreateTrustedKey();
        var incoming = IndustryPackageCodec.Verify(snapshot, key, coreVersion);
        if (expectedModuleId is not null && incoming.ModuleId != expectedModuleId)
            throw new InvalidDataException("Unexpected package module identity.");
        Directory.CreateDirectory(root);
        var path = PackagePath(incoming.ModuleId);
        using var gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (File.Exists(path))
        {
            var previous = Read(incoming.ModuleId) ?? throw new InvalidDataException("Installed package disappeared.");
            var order = Version.Parse(incoming.Version).CompareTo(Version.Parse(previous.Version));
            if (order < 0) return IndustryPackageInstallStatus.DowngradeRejected;
            if (order == 0)
                return previous.SchemaVersion == incoming.SchemaVersion && previous.MinimumCoreVersion == incoming.MinimumCoreVersion &&
                    previous.Products.SequenceEqual(incoming.Products)
                    ? IndustryPackageInstallStatus.AlreadyInstalled : IndustryPackageInstallStatus.VersionConflict;
        }

        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(snapshot);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
            return IndustryPackageInstallStatus.Installed;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>Reads and reauthenticates the installed manifest for an allowlisted module, or returns null when absent.</summary>
    /// <exception cref="InvalidDataException">Module identifier or cached data is invalid.</exception>
    public IndustryPackageManifest? Read(string moduleId)
    {
        var path = PackagePath(moduleId);
        if (!File.Exists(path)) return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (stream.Length <= 0 || stream.Length > IndustryPackageCodec.MaxEnvelopeBytes)
            throw new InvalidDataException("Cached package size invalid.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new InvalidDataException("Cached package changed during read.");
        using var key = CreateTrustedKey();
        var manifest = IndustryPackageCodec.Verify(bytes, key, coreVersion);
        if (manifest.ModuleId != moduleId) throw new InvalidDataException("Cached module identity mismatch.");
        return manifest;
    }

    private string PackagePath(string id)
    {
        if (!MexicanIndustryCatalog.Modules.Any(x => x.Id == id))
            throw new InvalidDataException("Unknown module.");
        return Path.Combine(root, id + ".retailplugin");
    }

    private RSA CreateTrustedKey()
    {
        var key = RSA.Create();
        try
        {
            // The trust configuration must contain a public SPKI key, never a key supplied by the package.
            if (!trustedPublicKeyPem.TrimStart().StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
                throw new InvalidDataException("Expected trusted publisher public key.");
            key.ImportFromPem(trustedPublicKeyPem);
            return key;
        }
        catch { key.Dispose(); throw; }
    }
}
