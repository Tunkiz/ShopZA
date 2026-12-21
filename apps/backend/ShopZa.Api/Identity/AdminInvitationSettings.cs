namespace ShopZa.Api.Identity;

public sealed record AdminInvitationSettings(
    bool Enabled, Uri? Origin, int LifetimeHours, int MinimumPasswordLength, IReadOnlySet<string> BlockedPasswordHashes)
{
    public static AdminInvitationSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection("AdminInvitations");
        if (!section.GetValue<bool>("Enabled"))
            return new(false, null, 0, 0, new HashSet<string>(StringComparer.Ordinal));

        var originText = section["Origin"];
        if (!Uri.TryCreate(originText, UriKind.Absolute, out var origin) ||
            origin.UserInfo.Length != 0 || origin.Query.Length != 0 || origin.Fragment.Length != 0 ||
            origin.AbsolutePath != "/" ||
            (origin.Scheme != Uri.UriSchemeHttps &&
             !(environment.IsDevelopment() && origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback)))
            throw new InvalidOperationException("AdminInvitations:Origin must be a trusted HTTPS origin.");

        var lifetimeHours = section.GetValue<int>("LifetimeHours");
        var minimumPasswordLength = section.GetValue<int>("MinimumPasswordLength");
        var blocklistPath = section["BlockedPasswordHashesPath"];
        if (lifetimeHours is < 1 or > 48 || minimumPasswordLength is < 12 or > 128 ||
            string.IsNullOrWhiteSpace(blocklistPath))
            throw new InvalidOperationException("Administrator invitation settings are missing or unsafe.");

        var fullPath = Path.GetFullPath(blocklistPath, environment.ContentRootPath);
        if (!File.Exists(fullPath))
            throw new InvalidOperationException("The configured administrator password blocklist was not found.");
        var hashes = File.ReadLines(fullPath)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (hashes.Count == 0 || hashes.Any(hash => hash.Length != 64 || !hash.All(Uri.IsHexDigit)))
            throw new InvalidOperationException("The administrator password blocklist must contain SHA-256 hashes.");

        _ = SmtpVerificationEmailSender.GetSettings(configuration, environment);
        return new(true, origin, lifetimeHours, minimumPasswordLength, hashes);
    }

    public bool IsPasswordAllowed(string password, string email)
    {
        if (password.Length < MinimumPasswordLength || password.Length > 128)
            return false;
        var localPart = email.Split('@')[0];
        if (localPart.Length >= 3 && password.Contains(localPart, StringComparison.OrdinalIgnoreCase))
            return false;
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(password)));
        return !BlockedPasswordHashes.Contains(hash);
    }
}
