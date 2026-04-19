namespace SecureShareHubAspNet.Services;

public class PasswordService
{
    public (string Hash, string Salt) HashPassword(string password)
    {
        return (BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12), string.Empty);
    }

    public bool VerifyPassword(string password, string storedHash, string storedSalt)
    {
        if (string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        if (storedHash.StartsWith("$2", StringComparison.Ordinal))
        {
            return BCrypt.Net.BCrypt.Verify(password, storedHash);
        }

        // Legacy compatibility for previously stored PBKDF2 demo accounts.
        if (string.IsNullOrWhiteSpace(storedSalt))
        {
            return false;
        }

        var salt = Convert.FromBase64String(storedSalt);
        var hash = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            100_000,
            System.Security.Cryptography.HashAlgorithmName.SHA256,
            32);

        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            hash,
            Convert.FromBase64String(storedHash));
    }
}
