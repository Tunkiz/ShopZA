namespace ShopZa.Api.Identity;

public sealed record VendorAuthenticationSettings(bool PasswordOnlyEnabled)
{
    public static VendorAuthenticationSettings FromConfiguration(IConfiguration configuration) =>
        configuration["VendorAuthentication:Mode"] switch
        {
            null or "Disabled" => new(false),
            "PasswordOnly" => new(true),
            _ => throw new InvalidOperationException("VendorAuthentication:Mode must be Disabled or PasswordOnly.")
        };
}
