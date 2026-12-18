namespace ShopZa.Infrastructure.Persistence;

public sealed class EmailVerification
{
    public Guid UserId { get; set; }
    public required string CodeHash { get; set; }
    public required string ProtectedCode { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

public sealed class VerificationRateLimit
{
    public int Id { get; set; }
    public DateTimeOffset WindowStart { get; set; }
    public int Attempts { get; set; }
}
