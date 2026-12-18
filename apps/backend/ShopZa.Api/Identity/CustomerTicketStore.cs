using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class CustomerTicketStore(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    ILogger<CustomerTicketStore> logger) : ITicketStore
{
    public Task<string> StoreAsync(AuthenticationTicket ticket) => StoreAsync(ticket, CancellationToken.None);
    public Task RenewAsync(string key, AuthenticationTicket ticket) => RenewAsync(key, ticket, CancellationToken.None);
    public Task<AuthenticationTicket?> RetrieveAsync(string key) => RetrieveAsync(key, CancellationToken.None);
    public Task RemoveAsync(string key) => RemoveAsync(key, CancellationToken.None);

    public async Task<string> StoreAsync(AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        var key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var hash = Hash(key);
        var expires = GetExpiry(ticket);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        db.CustomerSessions.Add(new CustomerSession
        {
            KeyHash = hash,
            ProtectedTicket = Protect(hash, ticket),
            ExpiresAt = expires
        });
        await db.SaveChangesAsync(cancellationToken);
        return key;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        var hash = Hash(key);
        var expires = GetExpiry(ticket);
        var payload = Protect(hash, ticket);
        var now = DateTimeOffset.UtcNow;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        // A conditional update cannot resurrect a row removed by logout or cleanup.
        await db.CustomerSessions.Where(session => session.KeyHash == hash && session.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(session => session.ProtectedTicket, payload)
                .SetProperty(session => session.ExpiresAt, expires), cancellationToken);
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key, CancellationToken cancellationToken)
    {
        var hash = Hash(key);
        var now = DateTimeOffset.UtcNow;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        var session = await db.CustomerSessions.AsNoTracking()
            .SingleOrDefaultAsync(session => session.KeyHash == hash && session.ExpiresAt > now, cancellationToken);
        if (session is null)
            return null;

        try
        {
            var bytes = protection.CreateProtector("ShopZa.CustomerTicket.v1", hash).Unprotect(session.ProtectedTicket);
            var ticket = TicketSerializer.Default.Deserialize(bytes);
            return ticket?.Properties.ExpiresUtc is { } expires && expires > DateTimeOffset.UtcNow ? ticket : null;
        }
        catch (CryptographicException exception)
        {
            logger.LogWarning("A customer session ticket could not be unprotected: {ErrorType}", exception.GetType().Name);
            return null;
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        var hash = Hash(key);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.CustomerSessions.Where(session => session.KeyHash == hash).ExecuteDeleteAsync(cancellationToken);
    }

    private byte[] Protect(string hash, AuthenticationTicket ticket) =>
        protection.CreateProtector("ShopZa.CustomerTicket.v1", hash).Protect(TicketSerializer.Default.Serialize(ticket));

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private static DateTimeOffset GetExpiry(AuthenticationTicket ticket) =>
        ticket.Properties.ExpiresUtc?.ToUniversalTime()
        ?? throw new InvalidOperationException("Customer session tickets must have an expiry.");
}
