using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Identity;

public sealed class VendorRegistrationTokenOptions : DataProtectionTokenProviderOptions;

public sealed class VendorRegistrationTokenProvider(
    IDataProtectionProvider protection,
    IOptions<VendorRegistrationTokenOptions> options,
    ILogger<DataProtectorTokenProvider<ShopZaUser>> logger)
    : DataProtectorTokenProvider<ShopZaUser>(
        protection, Microsoft.Extensions.Options.Options.Create<DataProtectionTokenProviderOptions>(options.Value), logger);

public sealed record VendorRegistrationSettings(VendorRegistrationPolicy? Policy)
{
    public static VendorRegistrationSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        if (!configuration.GetValue<bool>("VendorRegistration:Enabled"))
            return new(Policy: null);
        var origin = GetUri("VendorOrigin", originOnly: true);
        var termsUrl = GetUri("TermsUrl", originOnly: false);
        var privacyUrl = GetUri("PrivacyUrl", originOnly: false);
        var termsVersion = GetText("TermsVersion", 100);
        var privacyVersion = GetText("PrivacyVersion", 100);
        var consentText = GetText("ConsentText", 2000);
        var consentVersion = GetText("ConsentVersion", 100);
        var minutes = configuration.GetValue<int?>("VendorRegistration:VerificationLifetimeMinutes");
        if (minutes is null or <= 0)
            throw new InvalidOperationException("Vendor registration requires a positive verification lifetime.");
        return new(new VendorRegistrationPolicy(origin, termsUrl, termsVersion, privacyUrl, privacyVersion,
            consentText, consentVersion, minutes.Value));

        string GetText(string key, int maxLength)
        {
            var value = configuration[$"VendorRegistration:{key}"]?.Trim();
            if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
                throw new InvalidOperationException($"Vendor registration requires a valid {key}.");
            return value;
        }

        Uri GetUri(string key, bool originOnly)
        {
            var value = configuration[$"VendorRegistration:{key}"];
            if (string.IsNullOrWhiteSpace(value) || value.Length > 2048 ||
                !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.AbsoluteUri.Length > 2048 || !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Fragment) ||
                (originOnly && (uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query))) ||
                (uri.Scheme != Uri.UriSchemeHttps &&
                 !(originOnly && environment.IsDevelopment() && uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp)))
                throw new InvalidOperationException($"Vendor registration requires a trusted {key}.");
            return uri;
        }
    }
}
