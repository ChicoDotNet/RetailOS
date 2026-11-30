namespace RetailOS.Application.Identity;

/// <summary>Short-lived one-time code used to enroll a terminal into a specific logical cash register.</summary>
public sealed record TerminalPairingOffer(string Code, Guid RegisterId, string RegisterCode, string TerminalName, DateTimeOffset ExpiresAtUtc);

/// <summary>One-time terminal credential returned only after successful pairing redemption.</summary>
public sealed record TerminalCredential(Guid TerminalId, Guid RegisterId, string Secret);

/// <summary>Persisted terminal metadata exposed to branch administrators without revealing the terminal secret.</summary>
public sealed record LocalTerminal(Guid Id, Guid RegisterId, string Name, bool Enabled, DateTimeOffset CreatedAtUtc);

/// <summary>Authenticated terminal identity resolved by the branch server.</summary>
public sealed record TerminalAuthorization(Guid TerminalId, LocalRegister Register, string Name);

public interface ILocalTerminalEnrollment
{
    /// <summary>Creates a one-time pairing code for a registered cash register; only branch configuration administrators may create it.</summary>
    Task<TerminalPairingOffer?> CreateTerminalPairingAsync(string token, string registerCode, string terminalName, CancellationToken ct = default);

    /// <summary>Redeems a non-expired one-time code and returns the terminal secret exactly once.</summary>
    Task<TerminalCredential?> RedeemTerminalPairingAsync(string code, CancellationToken ct = default);

    /// <summary>Authenticates a terminal identifier and secret, returning its registered cash register when valid.</summary>
    Task<TerminalAuthorization?> AuthenticateTerminalAsync(Guid terminalId, string secret, CancellationToken ct = default);

    /// <summary>Lists enrolled terminals for branch administrators without exposing secrets.</summary>
    Task<IReadOnlyList<LocalTerminal>> ListTerminalsAsync(string token, CancellationToken ct = default);

    /// <summary>Revokes an enrolled terminal and prevents subsequent authentication.</summary>
    Task<bool> RevokeTerminalAsync(string token, Guid terminalId, CancellationToken ct = default);
}
