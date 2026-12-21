using System.Security.Cryptography;
using System.Text;

namespace ShopZa.Infrastructure.Shopping;

internal static class CartToken
{
    public static string Create() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
