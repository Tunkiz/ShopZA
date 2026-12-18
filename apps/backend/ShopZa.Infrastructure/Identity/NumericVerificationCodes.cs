using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace ShopZa.Infrastructure.Identity;

public sealed class NumericVerificationCodes
{
    private readonly byte[] _key;
    private readonly IDataProtector _protector;

    public NumericVerificationCodes(IConfiguration configuration, IDataProtectionProvider protection)
    {
        try
        {
            _key = Convert.FromBase64String(configuration["EmailVerification:HashKey"] ?? "");
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("EmailVerification:HashKey must be a base64-encoded random key.");
        }
        if (_key.Length < 32)
            throw new InvalidOperationException("EmailVerification:HashKey must contain at least 32 random bytes.");
        _protector = protection.CreateProtector("ShopZA.EmailVerification.Outbox.v1");
    }

    public static bool IsNumericCode(string? code) =>
        code is { Length: 12 } && code.All(c => c is >= '0' and <= '9');

    public static string Generate()
    {
        Span<char> digits = stackalloc char[12];
        for (var i = 0; i < digits.Length; i++)
            digits[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));
        return new string(digits);
    }

    public string Hash(string code) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(code)));

    public string HashEmail(string email) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes("resend-email:" + email)));

    public string Protect(string code) => _protector.Protect(code);
    public string Unprotect(string code) => _protector.Unprotect(code);
}
