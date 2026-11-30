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
    /// <summary>Initializes the local identity store before use.</summary>
    Task InitializeAsync(CancellationToken ct = default);
    /// <summary>Returns the persisted installation or null before provisioning.</summary>
    Task<InstallationInfo?> GetInstallationAsync(CancellationToken ct = default);
    /// <summary>Creates the initial local company, branch and owner when not already provisioned.</summary>
    Task<bool> ProvisionAsync(ProvisionRequest request, CancellationToken ct = default);
    /// <summary>Authenticates local credentials and returns the login outcome.</summary>
    Task<LoginResult> LoginAsync(string username, string password, CancellationToken ct = default);
    /// <summary>Validates the token and permission, returning the authenticated session only on success.</summary>
    Task<AuthenticatedSession?> AuthorizeAsync(string? token, LocalPermission permission, CancellationToken ct = default);
    /// <summary>Creates a local user if the session permits identity management.</summary>
    Task<bool> CreateUserAsync(string token, CreateUserRequest request, CancellationToken ct = default);
    /// <summary>Disables the named local user when the session is authorized.</summary>
    Task<bool> DisableUserAsync(string token, string username, CancellationToken ct = default);
    /// <summary>Revokes the specified local session token.</summary>
    void Logout(string? token);
}
