using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CVFlow.Infrastructure.Automation;

public static class WebhookSecurity
{
    public static Uri ValidateEndpoint(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Fragment) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
            throw new InvalidOperationException("Automation endpoint must use HTTPS, or HTTP on a loopback host.");
        return uri;
    }

    public static byte[] Sign(string timestamp, byte[] body, string secret)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        hmac.AppendData(Encoding.ASCII.GetBytes(timestamp + "."));
        hmac.AppendData(body);
        return hmac.GetHashAndReset();
    }

    public static bool Verify(string timestamp, string signature, byte[] body, string? secret, int windowSeconds)
    {
        if (string.IsNullOrWhiteSpace(secret) || windowSeconds is < 1 or > 3600 ||
            !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            seconds < DateTimeOffset.UtcNow.ToUnixTimeSeconds() - windowSeconds ||
            seconds > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + windowSeconds || signature.Length != 64)
            return false;
        try
        {
            return CryptographicOperations.FixedTimeEquals(Sign(timestamp, body, secret), Convert.FromHexString(signature));
        }
        catch (FormatException) { return false; }
    }
}
