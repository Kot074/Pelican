using System.Security.Cryptography;
using System.Text;

namespace Pelican.Proxy.Email;

public sealed class EmailPasswordProtector(IConfiguration configuration)
{
    private const int NonceLength = 12;
    private const int TagLength = 16;

    public string Encrypt(string password)
    {
        var plaintext = Encoding.UTF8.GetBytes(password);
        var payload = new byte[NonceLength + TagLength + plaintext.Length];
        var nonce = payload.AsSpan(0, NonceLength);
        RandomNumberGenerator.Fill(nonce);

        using var cipher = CreateCipher();
        try
        {
            cipher.Encrypt(nonce, plaintext, payload.AsSpan(NonceLength + TagLength),
                payload.AsSpan(NonceLength, TagLength));
            return Convert.ToBase64String(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public string Decrypt(string encryptedPassword)
    {
        var payload = Convert.FromBase64String(encryptedPassword);
        if (payload.Length <= NonceLength + TagLength)
            throw new CryptographicException("Invalid SMTP password payload.");

        var plaintext = new byte[payload.Length - NonceLength - TagLength];
        using var cipher = CreateCipher();
        try
        {
            cipher.Decrypt(payload.AsSpan(0, NonceLength), payload.AsSpan(NonceLength + TagLength),
                payload.AsSpan(NonceLength, TagLength), plaintext);
            return Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private AesGcm CreateCipher()
    {
        var secret = configuration["ServiceAuthentication:Key"];
        if (string.IsNullOrWhiteSpace(secret))
            throw new CryptographicException("SMTP password encryption requires ServiceAuthentication:Key.");

        var input = Encoding.UTF8.GetBytes(secret);
        var key = HMACSHA256.HashData(input, "Pelican SMTP password v1"u8);
        try
        {
            return new AesGcm(key, TagLength);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
