using Microsoft.AspNetCore.DataProtection;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class VendorTicketStore(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    ILogger<VendorTicketStore> logger)
    : SessionTicketStore<CustomerSession>(scopes, protection, logger, "ShopZa.VendorTicket.v1")
{
    protected override CustomerSession CreateRecord(string keyHash, byte[] protectedTicket, DateTimeOffset expiresAt) =>
        new() { KeyHash = keyHash, ProtectedTicket = protectedTicket, ExpiresAt = expiresAt };
}
