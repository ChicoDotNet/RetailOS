using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace RetailOS.Application.Identity;

/// <summary>Salted, versioned Identity V3 credentials; never persist the original password.</summary>
public sealed class LocalPasswordHasher
{
    private static readonly object Context = new();
    private readonly PasswordHasher<object> hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = 220_000
    }));

    /// <summary>Creates a password hash for local credential storage.</summary>
    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length is < 15 or > 128 || string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Use a passphrase from 15 to 128 characters.", nameof(password));
        return hasher.HashPassword(Context, password);
    }

    /// <summary>Checks a password against an encoded hash.</summary>
    public bool Verify(string? encodedHash, string? password)
    {
        if (string.IsNullOrWhiteSpace(encodedHash) || encodedHash.Length > 512
            || string.IsNullOrEmpty(password) || password.Length > 128)
            return false;
        try
        {
            return hasher.VerifyHashedPassword(Context, encodedHash, password) is
                PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
