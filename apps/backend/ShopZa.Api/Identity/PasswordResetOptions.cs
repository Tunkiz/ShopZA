using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Identity;

public sealed class PasswordResetTokenOptions : DataProtectionTokenProviderOptions;

public sealed class PasswordResetTokenProvider(
    IDataProtectionProvider protection,
    IOptions<PasswordResetTokenOptions> options,
    ILogger<DataProtectorTokenProvider<ShopZaUser>> logger)
    : DataProtectorTokenProvider<ShopZaUser>(
        protection, Microsoft.Extensions.Options.Options.Create<DataProtectionTokenProviderOptions>(options.Value), logger);

public sealed record PasswordResetSettings(Uri CustomerOrigin, int TokenLifetimeMinutes)
{
    public static PasswordResetSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        var value = configuration["PasswordReset:CustomerOrigin"];
        var minutes = configuration.GetValue<int?>("PasswordReset:TokenLifetimeMinutes");
        if (!Uri.TryCreate(value, UriKind.Absolute, out var origin) ||
            !string.IsNullOrEmpty(origin.UserInfo) || origin.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(origin.Query) || !string.IsNullOrEmpty(origin.Fragment) ||
            (origin.Scheme != Uri.UriSchemeHttps &&
             !(environment.IsDevelopment() && origin.IsLoopback && origin.Scheme == Uri.UriSchemeHttp)) ||
            minutes is null or <= 0)
        {
            throw new InvalidOperationException("Password reset requires a trusted customer origin and positive token lifetime.");
        }

        return new PasswordResetSettings(origin, minutes.Value);
    }
}

public sealed record VendorPasswordResetSettings(bool Enabled, Uri? VendorOrigin)
{
    public static VendorPasswordResetSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        if (!configuration.GetValue<bool>("VendorPasswordReset:Enabled"))
            return new(false, null);
        var value = configuration["VendorPasswordReset:VendorOrigin"];
        if (!Uri.TryCreate(value, UriKind.Absolute, out var origin) ||
            !string.IsNullOrEmpty(origin.UserInfo) || origin.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(origin.Query) || !string.IsNullOrEmpty(origin.Fragment) ||
            (origin.Scheme != Uri.UriSchemeHttps &&
             !(environment.IsDevelopment() && origin.IsLoopback && origin.Scheme == Uri.UriSchemeHttp)))
            throw new InvalidOperationException("Vendor password reset requires a trusted vendor origin.");
        return new(true, origin);
    }
}
