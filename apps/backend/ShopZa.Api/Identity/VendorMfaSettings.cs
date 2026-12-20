namespace ShopZa.Api.Identity;

public sealed record VendorMfaSettings(
    bool Enabled, bool Required, int ChallengeMinutes, int EnrollmentMinutes, int FailedAttempts, int LockoutMinutes)
{
    public static VendorMfaSettings FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("VendorMfa");
        if (!section.GetValue<bool>("Enabled"))
        {
            if (section.GetValue<bool>("Required"))
                throw new InvalidOperationException("Vendor MFA cannot be required when it is disabled.");
            return new(false, false, 0, 0, 0, 0);
        }
        var result = new VendorMfaSettings(true, section.GetValue<bool>("Required"),
            section.GetValue<int>("ChallengeMinutes"), section.GetValue<int>("EnrollmentMinutes"),
            section.GetValue<int>("FailedAttempts"), section.GetValue<int>("LockoutMinutes"));
        if (result.ChallengeMinutes is <= 0 or > 15 || result.EnrollmentMinutes is <= 0 or > 30 ||
            result.FailedAttempts is <= 0 or > 10 || result.LockoutMinutes is <= 0 or > 1440)
            throw new InvalidOperationException("Vendor MFA settings are missing or unsafe.");
        return result;
    }
}
