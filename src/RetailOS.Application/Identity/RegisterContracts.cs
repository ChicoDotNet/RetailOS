namespace RetailOS.Application.Identity;

/// <summary>A logical cash register within the current local branch; its identity is used as the existing device scope.</summary>
public sealed record LocalRegister(Guid Id, string Code, string Name);

public interface ILocalRegisters
{
    /// <summary>Lists registered cash registers for an authenticated operator.</summary>
    Task<IReadOnlyList<LocalRegister>> ListRegistersAsync(string token, CancellationToken ct = default);
    /// <summary>Creates a register with a unique normalized code, only for the owner; null denotes denial or duplicate.</summary>
    Task<LocalRegister?> CreateRegisterAsync(string token, string code, string name, CancellationToken ct = default);
    /// <summary>Authenticates credentials and binds the session to a persisted logical register in the installation.</summary>
    Task<LoginResult> LoginAtRegisterAsync(string username, string password, string registerCode, CancellationToken ct = default);
}
