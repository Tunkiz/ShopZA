namespace ShopZa.Infrastructure.Persistence;

public sealed class AdminSession : ISessionRecord
{
    public required string KeyHash { get; set; }
    public required byte[] ProtectedTicket { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
