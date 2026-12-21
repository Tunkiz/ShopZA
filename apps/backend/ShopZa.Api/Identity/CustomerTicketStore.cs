using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class CustomerTicketStore(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    ILogger<CustomerTicketStore> logger)
    : SessionTicketStore<CustomerSession>(scopes, protection, logger, "ShopZa.CustomerTicket.v1")
{
    internal static readonly object CurrentSessionKey = new();

    protected override void OnRetrieved(HttpContext context, string keyHash) =>
        context.Items[CurrentSessionKey] = keyHash;

    protected override CustomerSession CreateRecord(string keyHash, byte[] protectedTicket, DateTimeOffset expiresAt, AuthenticationTicket ticket) =>
        new()
        {
            KeyHash = keyHash, ProtectedTicket = protectedTicket, ExpiresAt = expiresAt,
            UserId = Guid.TryParse(ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                ? userId : throw new InvalidOperationException("Customer session has no valid user ID."),
            Portal = "Customer", IssuedAt = ticket.Properties.IssuedUtc
        };
}
