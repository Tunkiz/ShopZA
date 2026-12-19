namespace ShopZa.Infrastructure.Persistence;

public interface ISessionRecord
{
    string KeyHash { get; set; }
    byte[] ProtectedTicket { get; set; }
    DateTimeOffset ExpiresAt { get; set; }
}
