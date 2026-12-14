using System.Security.Cryptography;
using System.Text;

namespace VietPayments.Signing;

/// <summary>
/// HMAC signing and constant-time signature comparison used by the gateway packages.
/// </summary>
public static class PaymentSignature
{
    /// <summary>Computes HMAC-SHA256 over the UTF-8 bytes of <paramref name="data"/>.</summary>
    /// <param name="key">The secret key, as UTF-8 text.</param>
    /// <param name="data">The text to sign.</param>
    /// <returns>The signature as lowercase hex.</returns>
    public static string HmacSha256Hex(string key, string data)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(data);
        return ToLowerHex(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(data)));
    }

    /// <summary>Computes HMAC-SHA512 over the UTF-8 bytes of <paramref name="data"/>.</summary>
    /// <param name="key">The secret key, as UTF-8 text.</param>
    /// <param name="data">The text to sign.</param>
    /// <returns>The signature as lowercase hex.</returns>
    public static string HmacSha512Hex(string key, string data)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(data);
        return ToLowerHex(HMACSHA512.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(data)));
    }

    /// <summary>
    /// Compares two hex signatures in constant time, ignoring hex letter case.
    /// </summary>
    /// <param name="expectedHex">The signature computed locally.</param>
    /// <param name="actualHex">The signature received from the gateway.</param>
    /// <returns><see langword="true"/> when both are non-empty and equal.</returns>
    public static bool HexEquals(string? expectedHex, string? actualHex)
    {
        if (string.IsNullOrEmpty(expectedHex) || string.IsNullOrEmpty(actualHex))
        {
            return false;
        }

        // Lowercase first: some gateways send uppercase hex. The comparison itself is constant-time.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedHex.ToLowerInvariant()),
            Encoding.UTF8.GetBytes(actualHex.ToLowerInvariant()));
    }

    private static string ToLowerHex(byte[] hash) =>
#if NET9_0_OR_GREATER
        Convert.ToHexStringLower(hash);
#else
        Convert.ToHexString(hash).ToLowerInvariant();
#endif
}
