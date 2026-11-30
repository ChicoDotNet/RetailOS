using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RetailOS.Application.Branch;
using RetailOS.Application.Identity;

namespace RetailOS.Desktop.WinForms.Branch;

/// <summary>Windows CurrentUser DPAPI storage for one branch-service terminal credential.</summary>
public sealed class WindowsBranchCredentialStore
{
    private static readonly byte[] Entropy = SHA256.HashData(Encoding.UTF8.GetBytes("RetailOS.BranchTerminalCredential.v1"));
    private readonly string path;

    /// <summary>Creates a credential store at the specified local file path.</summary>
    public WindowsBranchCredentialStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        this.path = Path.GetFullPath(path);
    }

    /// <summary>Encrypts and atomically stores the endpoint and terminal secret for the current Windows user.</summary>
    public void Save(BranchStoredCredential value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _ = BranchServiceClient.ValidateEndpoint(value.Endpoint);
        if (value.Credential.TerminalId == Guid.Empty || value.Credential.RegisterId == Guid.Empty || value.Credential.Secret.Length != 64 || value.Credential.Secret.Any(ch => !Uri.IsHexDigit(ch)))
            throw new ArgumentException("Invalid branch terminal credential.", nameof(value));
        var clear = JsonSerializer.SerializeToUtf8Bytes(value);
        var encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser);
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(encrypted);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        CryptographicOperations.ZeroMemory(clear);
    }

    /// <summary>Decrypts the stored credential for the current Windows user, returning null when no pairing exists.</summary>
    /// <exception cref="InvalidDataException">Stored data is damaged, belongs to another user or violates the branch credential contract.</exception>
    public BranchStoredCredential? Load()
    {
        if (!File.Exists(path)) return null;
        try
        {
            var encrypted = File.ReadAllBytes(path);
            var clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            try
            {
                var value = JsonSerializer.Deserialize<BranchStoredCredential>(clear) ?? throw new InvalidDataException("Credential payload is empty.");
                _ = BranchServiceClient.ValidateEndpoint(value.Endpoint);
                if (value.Credential.TerminalId == Guid.Empty || value.Credential.RegisterId == Guid.Empty || value.Credential.Secret.Length != 64 || value.Credential.Secret.Any(ch => !Uri.IsHexDigit(ch)))
                    throw new InvalidDataException("Credential payload is invalid.");
                return value;
            }
            finally { CryptographicOperations.ZeroMemory(clear); }
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException or IOException)
        {
            throw new InvalidDataException("Branch credential cannot be decrypted or validated.", ex);
        }
    }

    /// <summary>Deletes the encrypted local pairing credential when present.</summary>
    public void Clear()
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

/// <summary>Endpoint and encrypted-at-rest terminal credential persisted by the Windows POS client.</summary>
public sealed record BranchStoredCredential(Uri Endpoint, TerminalCredential Credential);
