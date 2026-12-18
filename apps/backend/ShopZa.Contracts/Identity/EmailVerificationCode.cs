using System.Buffers.Text;
using System.Text;

namespace ShopZa.Contracts.Identity;

public static class EmailVerificationCode
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static string Create(Guid userId, string encodedIdentityToken) =>
        $"{userId:N}.{encodedIdentityToken}";

    public static bool TryDecode(string? code, out Guid userId, out string identityToken)
    {
        userId = default;
        identityToken = string.Empty;
        if (code is null || code.Length > 2048)
            return false;

        var separator = code.IndexOf('.');
        if (separator != 32 || separator != code.LastIndexOf('.') ||
            !Guid.TryParseExact(code.AsSpan(0, separator), "N", out userId) || userId == Guid.Empty ||
            !TryDecodeIdentityToken(code[(separator + 1)..], out identityToken))
        {
            userId = default;
            identityToken = string.Empty;
            return false;
        }

        return true;
    }

    public static bool TryGetUserId(string? code, out Guid userId)
    {
        userId = default;
        if (code is null)
            return false;

        var separator = code.IndexOf('.');
        return separator == 32 &&
            Guid.TryParseExact(code.AsSpan(0, separator), "N", out userId) &&
            userId != Guid.Empty;
    }

    public static bool TryDecodeIdentityToken(string? encodedToken, out string identityToken)
    {
        identityToken = string.Empty;
        if (string.IsNullOrEmpty(encodedToken) || encodedToken.Length > 2000)
            return false;

        try
        {
            var decoded = Base64Url.DecodeFromChars(encodedToken);
            if (!string.Equals(Base64Url.EncodeToString(decoded), encodedToken, StringComparison.Ordinal))
                return false;

            identityToken = StrictUtf8.GetString(decoded);
            if (identityToken.Length > 0)
                return true;
        }
        catch (FormatException)
        {
        }
        catch (DecoderFallbackException)
        {
        }

        identityToken = string.Empty;
        return false;
    }
}
