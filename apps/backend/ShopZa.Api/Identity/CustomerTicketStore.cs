using Microsoft.AspNetCore.DataProtection;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class CustomerTicketStore(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    ILogger<CustomerTicketStore> logger)
    : SessionTicketStore<CustomerSession>(scopes, protection, logger, "ShopZa.CustomerTicket.v1")
{
    protected override CustomerSession CreateRecord(string keyHash, byte[] protectedTicket, DateTimeOffset expiresAt) =>
        new() { KeyHash = keyHash, ProtectedTicket = protectedTicket, ExpiresAt = expiresAt };
}
