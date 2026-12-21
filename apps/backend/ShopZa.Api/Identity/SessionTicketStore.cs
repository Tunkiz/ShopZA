using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public abstract class SessionTicketStore<TSession>(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    ILogger logger,
    string purpose) : ITicketStore where TSession : class, ISessionRecord
{
    protected abstract TSession CreateRecord(string keyHash, byte[] protectedTicket, DateTimeOffset expiresAt, AuthenticationTicket ticket);

    protected virtual void OnRetrieved(HttpContext context, string keyHash) { }

    public Task<string> StoreAsync(AuthenticationTicket ticket) => StoreAsync(ticket, CancellationToken.None);
    public Task RenewAsync(string key, AuthenticationTicket ticket) => RenewAsync(key, ticket, CancellationToken.None);
    public Task<AuthenticationTicket?> RetrieveAsync(string key) => RetrieveAsync(key, CancellationToken.None);
    public Task RemoveAsync(string key) => RemoveAsync(key, CancellationToken.None);

    public async Task<string> StoreAsync(AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        var key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var hash = Hash(key);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        db.Set<TSession>().Add(CreateRecord(hash, Protect(hash, ticket), GetExpiry(ticket), ticket));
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
        await db.Set<TSession>().Where(session => session.KeyHash == hash && session.ExpiresAt > now)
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
        var session = await db.Set<TSession>().AsNoTracking()
            .SingleOrDefaultAsync(session => session.KeyHash == hash && session.ExpiresAt > now, cancellationToken);
        if (session is null)
            return null;

        try
        {
            var bytes = protection.CreateProtector(purpose, hash).Unprotect(session.ProtectedTicket);
            var ticket = TicketSerializer.Default.Deserialize(bytes);
            return ticket?.Properties.ExpiresUtc is { } expires && expires > DateTimeOffset.UtcNow ? ticket : null;
        }

        catch (CryptographicException exception)
        {
            logger.LogWarning("A session ticket could not be unprotected: {ErrorType}", exception.GetType().Name);
            return null;
        }
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key, HttpContext context, CancellationToken cancellationToken)
    {
        var ticket = await RetrieveAsync(key, cancellationToken);
        if (ticket is not null) OnRetrieved(context, Hash(key));
        return ticket;
    }

    internal AuthenticationTicket? TryRead(string keyHash, byte[] protectedTicket)
    {
        try
        {
            return TicketSerializer.Default.Deserialize(protection.CreateProtector(purpose, keyHash).Unprotect(protectedTicket));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        var hash = Hash(key);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Set<TSession>().Where(session => session.KeyHash == hash).ExecuteDeleteAsync(cancellationToken);
    }

    private byte[] Protect(string hash, AuthenticationTicket ticket) =>
        protection.CreateProtector(purpose, hash).Protect(TicketSerializer.Default.Serialize(ticket));

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private static DateTimeOffset GetExpiry(AuthenticationTicket ticket) =>
        ticket.Properties.ExpiresUtc?.ToUniversalTime()
        ?? throw new InvalidOperationException("Session tickets must have an expiry.");
}
