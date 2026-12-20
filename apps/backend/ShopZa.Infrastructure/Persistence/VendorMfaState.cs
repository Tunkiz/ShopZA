namespace ShopZa.Infrastructure.Persistence;

public sealed class VendorMfaState
{
    public Guid UserId { get; set; }
    public byte[]? ProtectedKey { get; set; }
    public byte[]? ProtectedPendingKey { get; set; }
    public DateTimeOffset? PendingExpiresAt { get; set; }
    public long? LastAcceptedStep { get; set; }
    public int FailedCount { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public Guid? Generation { get; set; }
}

public sealed class VendorMfaChallenge
{
    public required string KeyHash { get; set; }
    public Guid UserId { get; set; }
    public required string SecurityStamp { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class VendorMfaRecoveryCode
{
    public Guid UserId { get; set; }
    public required string CodeHash { get; set; }
}
