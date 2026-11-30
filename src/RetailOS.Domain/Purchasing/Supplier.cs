namespace RetailOS.Domain.Purchasing;

public sealed record Supplier(Guid Id, string Name, string NormalizedName, string? TaxId, string? Phone, string? Email, bool Active)
{
    /// <summary>Creates a supplier with normalized name and optional contact information.</summary>
    public static Supplier Create(Guid id, string name, string? taxId = null, string? phone = null, string? email = null)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150)
            throw new ArgumentException("Supplier identifier and a name from 1 to 150 characters are required.");
        var tax = string.IsNullOrWhiteSpace(taxId) ? null : taxId.Trim().ToUpperInvariant();
        if (tax is { Length: > 13 } || (tax is not null && tax.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '&')))
            throw new ArgumentException("Supplier tax identifier is invalid.", nameof(taxId));
        var tel = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        var mail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        if (tel is { Length: > 40 } || mail is { Length: > 254 } ||
            (mail is not null && (!System.Net.Mail.MailAddress.TryCreate(mail, out var parsed) || parsed.Address != mail)))
            throw new ArgumentException("Supplier contact information is invalid.");
        var clean = name.Trim();
        return new(id, clean, clean.Normalize().ToUpperInvariant(), tax, tel, mail, true);
    }
}
