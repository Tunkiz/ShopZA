using Microsoft.AspNetCore.DataProtection;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class AdminTicketStore(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    ILogger<AdminTicketStore> logger)
    : SessionTicketStore<AdminSession>(scopes, protection, logger, "ShopZa.AdminTicket.v1")
{
    protected override AdminSession CreateRecord(string keyHash, byte[] protectedTicket, DateTimeOffset expiresAt) =>
        new() { KeyHash = keyHash, ProtectedTicket = protectedTicket, ExpiresAt = expiresAt };
}
