using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Identity;

public sealed record ProvisionRequest(string Company, string Branch, string Username, string Password);
public sealed record InstallationInfo(BranchScope Scope, string Company, string Branch);
public sealed record AuthenticatedSession(string Token, Guid UserId, string Username, LocalRole Role, InstallationInfo Installation, DateTimeOffset ExpiresAt);
public enum LoginStatus { Success, Rejected, Locked, NotProvisioned }
public sealed record LoginResult(LoginStatus Status, AuthenticatedSession? Session);
public sealed record CreateUserRequest(string Username, string Password, LocalRole Role);
public interface ILocalIdentity
{
    Task InitializeAsync(CancellationToken ct = default);
    Task<InstallationInfo?> GetInstallationAsync(CancellationToken ct = default);
    Task<bool> ProvisionAsync(ProvisionRequest request, CancellationToken ct = default);
    Task<LoginResult> LoginAsync(string username, string password, CancellationToken ct = default);
    Task<AuthenticatedSession?> AuthorizeAsync(string? token, LocalPermission permission, CancellationToken ct = default);
    Task<bool> CreateUserAsync(string token, CreateUserRequest request, CancellationToken ct = default);
    Task<bool> DisableUserAsync(string token, string username, CancellationToken ct = default);
    void Logout(string? token);
}
