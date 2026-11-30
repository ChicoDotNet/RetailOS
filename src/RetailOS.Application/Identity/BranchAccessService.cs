namespace RetailOS.Application.Identity;

/// <summary>Combines terminal and user authentication so branch service requests cannot change register scope client-side.</summary>
public sealed class BranchAccessService(ILocalIdentity identity, ILocalRegisters registers, ILocalTerminalEnrollment terminals)
{
    /// <summary>Authenticates a terminal and user credentials, binding the resulting user session to the terminal's registered cash register.</summary>
    public async Task<LoginResult> LoginAsync(Guid terminalId, string terminalSecret, string username, string password, CancellationToken ct = default)
    {
        var terminal = await terminals.AuthenticateTerminalAsync(terminalId, terminalSecret, ct);
        if (terminal is null) return new(LoginStatus.Rejected, null);
        return await registers.LoginAtRegisterAsync(username, password, terminal.Register.Code, ct);
    }

    /// <summary>Validates both terminal credentials and a user session permission and requires their register scopes to match.</summary>
    public async Task<AuthenticatedSession?> AuthorizeAsync(Guid terminalId, string terminalSecret, string? userToken,
        LocalPermission permission, CancellationToken ct = default)
    {
        var terminal = await terminals.AuthenticateTerminalAsync(terminalId, terminalSecret, ct);
        if (terminal is null) return null;
        var session = await identity.AuthorizeAsync(userToken, permission, ct);
        return session?.Installation.Scope.DeviceId == terminal.Register.Id ? session : null;
    }
}
