using System.Security.Cryptography;
using System.Text;

namespace Pinqponq.Identity.Sessions;

/// <summary>Creates random secrets and the hashes that are stored in their place.</summary>
internal static class SecretValue
{
    private const int ByteLength = 32;

    public static string Generate() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(ByteLength))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static string Hash(string secret) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    public static bool IsMatch(string secret, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(secret)),
            Encoding.ASCII.GetBytes(storedHash));
}
