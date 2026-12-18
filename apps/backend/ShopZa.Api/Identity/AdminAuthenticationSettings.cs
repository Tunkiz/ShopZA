namespace ShopZa.Api.Identity;

public sealed record AdminAuthenticationSettings(
    bool Enabled, int IdleMinutes, int AbsoluteMinutes, int ChallengeMinutes,
    int FailedAttempts, int LockoutMinutes, int RequestsPerMinute)
{
    public static AdminAuthenticationSettings FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("AdminAuthentication");
        if (!section.GetValue<bool>("Enabled"))
            return new(false, 0, 0, 0, 0, 0, 0);

        var settings = new AdminAuthenticationSettings(
            true,
            section.GetValue<int>("IdleMinutes"),
            section.GetValue<int>("AbsoluteMinutes"),
            section.GetValue<int>("ChallengeMinutes"),
            section.GetValue<int>("FailedAttempts"),
            section.GetValue<int>("LockoutMinutes"),
            section.GetValue<int>("RequestsPerMinute"));
        if (settings.IdleMinutes <= 0 || settings.AbsoluteMinutes <= settings.IdleMinutes ||
            settings.AbsoluteMinutes >= 14 * 24 * 60 ||
            settings.ChallengeMinutes <= 0 || settings.ChallengeMinutes > 15 ||
            settings.FailedAttempts <= 0 || settings.LockoutMinutes <= 0 ||
            settings.RequestsPerMinute <= 0 || settings.RequestsPerMinute >= 30)
            throw new InvalidOperationException("Administrator authentication settings are missing or unsafe.");
        return settings;
    }
}
