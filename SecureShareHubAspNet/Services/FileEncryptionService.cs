using System.Security.Cryptography;
namespace SecureShareHubAspNet.Services;

public class FileEncryptionService(IConfiguration configuration)
{
    private readonly byte[] _key = LoadKey(configuration);

    private static byte[] LoadKey(IConfiguration configuration)
    {
        var configuredKey = configuration["Security:FileEncryptionKey"];
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            throw new InvalidOperationException("Security:FileEncryptionKey must be configured with a Base64-encoded 32-byte key.");
        }

        var key = Convert.FromBase64String(configuredKey);
        if (key.Length != 32)
        {
            throw new InvalidOperationException("Security:FileEncryptionKey must decode to exactly 32 bytes for AES-256-GCM.");
        }

        return key;
    }

    public byte[] Encrypt(byte[] plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        using var aesGcm = new AesGcm(_key, 16);
        aesGcm.Encrypt(nonce, plaintext, ciphertext, tag);
        return [.. nonce, .. tag, .. ciphertext];
    }

    public byte[] Decrypt(byte[] blob)
    {
        var nonce = blob[..12];
        var tag = blob[12..28];
        var ciphertext = blob[28..];
        var plaintext = new byte[ciphertext.Length];
        using var aesGcm = new AesGcm(_key, 16);
        aesGcm.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }
}
