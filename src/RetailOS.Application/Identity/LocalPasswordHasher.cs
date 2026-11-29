namespace RetailOS.Application.Identity;

public sealed class LocalPasswordHasher
{
    public string Hash(string password) => throw new NotImplementedException("I06 RED");
    public bool Verify(string? encodedHash, string? password) => throw new NotImplementedException("I06 RED");
}
