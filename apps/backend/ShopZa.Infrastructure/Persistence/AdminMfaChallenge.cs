namespace ShopZa.Infrastructure.Persistence;

public sealed class AdminMfaChallenge
{
    public required string KeyHash { get; set; }
    public Guid UserId { get; set; }
    public required string SecurityStamp { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
