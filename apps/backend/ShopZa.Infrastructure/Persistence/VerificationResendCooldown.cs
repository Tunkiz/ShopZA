namespace ShopZa.Infrastructure.Persistence;

public sealed class VerificationResendCooldown
{
    public required string EmailKey { get; set; }
    public DateTimeOffset NextAllowedAt { get; set; }
}
