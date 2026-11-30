using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Plugins;

/// <summary>Declarative generic product package, signed by the publisher; never contains commercial stock, prices or executable code.</summary>
public sealed record IndustryPackageManifest(int SchemaVersion, string ModuleId, string Version, string MinimumCoreVersion,
    IReadOnlyList<MasterProductTemplate> Products);

public static class IndustryPackageCodec
{
    public const int MaxEnvelopeBytes = 4_000_000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16,
        PropertyNameCaseInsensitive = false
    };
    // Signature covers the exact serialized manifest bytes, not a lossy reserialization.
    private sealed record Envelope(byte[] Payload, byte[] Signature);

    /// <summary>Signs a validated schema-v1 manifest using the publisher's RSA private key (minimum 2048 bits), PSS and SHA-256.</summary>
    /// <exception cref="InvalidDataException">Manifest or key does not satisfy the package contract.</exception>
    public static byte[] Sign(IndustryPackageManifest manifest, RSA publisher)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        Validate(manifest);
        CheckKey(publisher);
        var payload = JsonSerializer.SerializeToUtf8Bytes(manifest, Json);
        var signature = publisher.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        var result = JsonSerializer.SerializeToUtf8Bytes(new Envelope(payload, signature), Json);
        if (result.Length > MaxEnvelopeBytes) throw new InvalidDataException("Package too large.");
        return result;
    }

    /// <summary>Verifies exact payload bytes against a separately trusted RSA key, checks the schema and minimum core version, and returns a read-only product list.</summary>
    /// <exception cref="InvalidDataException">Package is malformed, incompatible or not authenticated.</exception>
    public static IndustryPackageManifest Verify(ReadOnlySpan<byte> bytes, RSA trustedPublisher, Version coreVersion)
    {
        ArgumentNullException.ThrowIfNull(trustedPublisher);
        ArgumentNullException.ThrowIfNull(coreVersion);
        CheckKey(trustedPublisher);
        if (bytes.Length == 0 || bytes.Length > MaxEnvelopeBytes) throw new InvalidDataException("Package size invalid.");
        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(bytes, Json);
            if (envelope?.Payload is not { Length: > 0 } payload || envelope.Signature is not { Length: > 0 } signature ||
                !trustedPublisher.VerifyData(payload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
                throw new InvalidDataException("Package signature invalid.");
            var manifest = JsonSerializer.Deserialize<IndustryPackageManifest>(payload, Json)
                ?? throw new InvalidDataException("Missing manifest.");
            Validate(manifest);
            if (ParseVersion(manifest.MinimumCoreVersion) > coreVersion)
                throw new InvalidDataException("Incompatible core version.");
            return manifest with { Products = Array.AsReadOnly(manifest.Products.ToArray()) };
        }
        catch (Exception ex) when (ex is JsonException or CryptographicException)
        {
            throw new InvalidDataException("Invalid industry package.", ex);
        }
    }

    private static void CheckKey(RSA publisher)
    {
        if (publisher.KeySize < 2048) throw new InvalidDataException("Publisher RSA key is too small.");
    }

    private static Version ParseVersion(string? value)
    {
        if (value is null || !Version.TryParse(value, out var version) || version.Build < 0 || version.Revision != -1 ||
            version.ToString(3) != value)
            throw new InvalidDataException("Expected canonical major.minor.patch version.");
        return version;
    }

    private static void Validate(IndustryPackageManifest manifest)
    {
        if (manifest is null || manifest.SchemaVersion != 1 ||
            !MexicanIndustryCatalog.Modules.Any(x => x.Id == manifest.ModuleId) ||
            manifest.Products is null || manifest.Products.Count > 10_000)
            throw new InvalidDataException("Invalid module, schema or product count.");
        _ = ParseVersion(manifest.Version);
        _ = ParseVersion(manifest.MinimumCoreVersion);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var product in manifest.Products)
        {
            if (product is null || product.Id is null || product.Id.Length > 64 ||
                !Regex.IsMatch(product.Id, @"\Amx\.generic\.[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant) ||
                !ids.Add(product.Id) || string.IsNullOrWhiteSpace(product.Name) || product.Name.Length > 200 ||
                product.Name.Any(char.IsControl) || product.Unit is not ("pza" or "kg" or "l" or "m"))
                throw new InvalidDataException("Invalid or duplicate generic product.");
        }
    }
}
