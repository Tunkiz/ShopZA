namespace ShopZa.Infrastructure.Persistence;

public sealed class AdminInvitation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Email { get; set; }
    public required string NormalizedEmail { get; set; }
    public required string Role { get; set; }
    public Guid InvitedBy { get; set; }
    public Guid? TargetUserId { get; set; }
    public required string Reason { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public Guid? EnrollingUserId { get; set; }
    public bool IsMfaRecovery { get; set; }
}

public sealed class AdminMfaRecoveryCode
{
    public Guid UserId { get; set; }
    public required string CodeHash { get; set; }
}
