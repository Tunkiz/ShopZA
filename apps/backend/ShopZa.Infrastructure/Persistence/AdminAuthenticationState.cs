namespace ShopZa.Infrastructure.Persistence;

public sealed class AdminAuthenticationState
{
    public Guid UserId { get; set; }
    public int FailedCount { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public string? ProtectedRecentCodes { get; set; }
    public DateTimeOffset? CodeReplayUntil { get; set; }
}
