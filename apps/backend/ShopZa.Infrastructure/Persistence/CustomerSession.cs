namespace ShopZa.Infrastructure.Persistence;

public sealed class CustomerSession : ISessionRecord
{
    public required string KeyHash { get; set; }
    public required byte[] ProtectedTicket { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid? UserId { get; set; }
    public string? Portal { get; set; }
    public DateTimeOffset? IssuedAt { get; set; }
}
