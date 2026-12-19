namespace ShopZa.Infrastructure.Persistence;

public sealed class VendorRegistration
{
    public Guid UserId { get; set; }
    public required string TermsUrl { get; set; }
    public required string TermsVersion { get; set; }
    public required string PrivacyUrl { get; set; }
    public required string PrivacyVersion { get; set; }
    public required string ConsentText { get; set; }
    public required string ConsentVersion { get; set; }
    public DateTimeOffset AcceptedAt { get; set; }
}
