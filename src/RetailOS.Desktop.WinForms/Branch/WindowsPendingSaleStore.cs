using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RetailOS.Application.Branch;

namespace RetailOS.Desktop.WinForms.Branch;

/// <summary>Encrypted client-side locator of a remotely submitted sale whose result may not have been confirmed.</summary>
public sealed record PendingSaleReference(Uri Endpoint, Guid TerminalId, Guid RegisterId, string Username,
    Guid SaleId, DateTimeOffset CreatedAtUtc);

/// <summary>CurrentUser DPAPI journal of uncertain remote sale IDs. Never stores credentials, tenders or cart lines.</summary>
public sealed class WindowsPendingSaleStore(string directory)
{
    private static readonly byte[] Entropy = SHA256.HashData(Encoding.UTF8.GetBytes("RetailOS.UncertainSaleId.v1"));
    private readonly string folder = Path.GetFullPath(directory);

    private static PendingSaleReference Normalize(PendingSaleReference sale)
    {
        ArgumentNullException.ThrowIfNull(sale);
        _ = BranchServiceClient.ValidateEndpoint(sale.Endpoint);
        if (sale.TerminalId == Guid.Empty || sale.RegisterId == Guid.Empty || sale.SaleId == Guid.Empty ||
            string.IsNullOrWhiteSpace(sale.Username) || sale.Username.Trim().Length > 64 ||
            sale.Username.Any(char.IsControl) || sale.CreatedAtUtc == default)
            throw new ArgumentException("Invalid pending sale reference.", nameof(sale));
        return sale with { Username = sale.Username.Trim().ToUpperInvariant() };
    }

    private string FilePath(Guid saleId)
    {
        if (saleId == Guid.Empty) throw new ArgumentException("Sale ID is required.", nameof(saleId));
        return Path.Combine(folder, saleId.ToString("N") + ".bin");
    }

    /// <summary>Atomically journals a sale ID before its remote checkout request; repeating the identical reference is safe.</summary>
    /// <exception cref="InvalidDataException">An existing ID conflicts with another reference or is corrupt.</exception>
    public void Record(PendingSaleReference sale)
    {
        var normalized = Normalize(sale);
        Directory.CreateDirectory(folder);
        var target = FilePath(normalized.SaleId);
        if (File.Exists(target))
        {
            var prior = ReadFile(target);
            // A retry may be initiated later; time of first submission is intentionally immutable.
            if (prior.Endpoint != normalized.Endpoint || prior.TerminalId != normalized.TerminalId ||
                prior.RegisterId != normalized.RegisterId || prior.Username != normalized.Username ||
                prior.SaleId != normalized.SaleId)
                throw new InvalidDataException("Pending sale identifier already belongs to different context.");
            return;
        }
        if (Directory.EnumerateFiles(folder, "*.bin").Take(501).Count() >= 500)
            throw new InvalidDataException("Too many unresolved sale references; reconcile before sending more.");
        var clear = JsonSerializer.SerializeToUtf8Bytes(normalized);
        byte[] encrypted;
        try { encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser); }
        finally { CryptographicOperations.ZeroMemory(clear); }
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(encrypted);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, target);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    /// <summary>Lists locally unresolved sale IDs for the exact branch origin, terminal and username, newest first.</summary>
    /// <exception cref="InvalidDataException">A pending journal entry is corrupt or cannot be decrypted for the current Windows user.</exception>
    public IReadOnlyList<PendingSaleReference> List(Uri endpoint, Guid terminalId, string username)
    {
        _ = BranchServiceClient.ValidateEndpoint(endpoint);
        if (terminalId == Guid.Empty || string.IsNullOrWhiteSpace(username)) throw new ArgumentException("Terminal and username required.");
        if (!Directory.Exists(folder)) return [];
        var normalizedUsername = username.Trim().ToUpperInvariant();
        var files = Directory.EnumerateFiles(folder, "*.bin").Take(501).ToArray();
        if (files.Length > 500) throw new InvalidDataException("Too many unresolved sale references.");
        return files.Select(ReadFile)
            .Where(x => x.Endpoint == endpoint && x.TerminalId == terminalId && x.Username == normalizedUsername)
            .OrderByDescending(x => x.CreatedAtUtc).ToArray();
    }

    /// <summary>Deletes one local reference only after a confirmed receipt or definitive non-commit outcome.</summary>
    public void Remove(Guid saleId)
    {
        var path = FilePath(saleId);
        if (File.Exists(path)) File.Delete(path);
    }

    private static PendingSaleReference ReadFile(string path)
    {
        try
        {
            var encrypted = File.ReadAllBytes(path);
            if (encrypted.Length is < 8 or > 65536) throw new InvalidDataException("Pending sale file size is invalid.");
            var clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            try
            {
                var parsed = JsonSerializer.Deserialize<PendingSaleReference>(clear) ??
                    throw new InvalidDataException("Missing pending sale reference.");
                var reference = Normalize(parsed);
                if (!string.Equals(Path.GetFileName(path), reference.SaleId.ToString("N") + ".bin", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Pending sale reference ID does not match filename.");
                return reference;
            }
            finally { CryptographicOperations.ZeroMemory(clear); }
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            throw new InvalidDataException("Pending sale cannot be decrypted or validated.", ex);
        }
    }
}
