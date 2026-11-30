using RetailOS.Application.Identity;

namespace RetailOS.Application.Plugins;

public enum IndustryPackageInstallStatus { Installed, AlreadyInstalled, VersionConflict, DowngradeRejected, Denied }

public interface IIndustryPackageInstaller
{
    /// <summary>Verifies and installs a data package without changing any commercial records.</summary>
    IndustryPackageInstallStatus Install(ReadOnlySpan<byte> bytes, string? expectedModuleId = null);
}

public sealed class IndustryPackageInstallation(ILocalIdentity identity, IIndustryPackageInstaller installer)
{
    /// <summary>Installs a package only for a session authorized to administer the installation's catalog.</summary>
    public async Task<IndustryPackageInstallStatus> InstallAsync(string token, ReadOnlyMemory<byte> bytes, CancellationToken ct = default, string? expectedModuleId = null)
    {
        if (await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct) is null)
            return IndustryPackageInstallStatus.Denied;
        ct.ThrowIfCancellationRequested();
        return installer.Install(bytes.Span, expectedModuleId);
    }
}
