using RetailOS.Application.Identity;

namespace RetailOS.Persistence.Local.Identity;

public sealed class LocalIdentityStore(string path, TimeProvider? clock = null) : ILocalIdentity
{
    public Task InitializeAsync(CancellationToken ct = default) => throw new NotImplementedException("I06 RED");
    public Task<InstallationInfo?> GetInstallationAsync(CancellationToken ct = default) => throw new NotImplementedException("I06 RED");
    public Task<bool> ProvisionAsync(ProvisionRequest request, CancellationToken ct = default) => throw new NotImplementedException("I06 RED");
    public Task<LoginResult> LoginAsync(string username, string password, CancellationToken ct = default) => throw new NotImplementedException("I06 RED");
    public Task<AuthenticatedSession?> AuthorizeAsync(string? token, LocalPermission permission, CancellationToken ct = default) => throw new NotImplementedException("I06 RED");
    public Task<bool> CreateUserAsync(string token, CreateUserRequest request, CancellationToken ct = default) => throw new NotImplementedException("I06 RED");
    public Task<bool> DisableUserAsync(string token, string username, CancellationToken ct = default) => throw new NotImplementedException("I06 RED");
    public void Logout(string? token) => throw new NotImplementedException("I06 RED");
}
