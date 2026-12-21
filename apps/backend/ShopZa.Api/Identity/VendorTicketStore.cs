using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class VendorTicketStore(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    ILogger<VendorTicketStore> logger)
    : SessionTicketStore<CustomerSession>(scopes, protection, logger, "ShopZa.VendorTicket.v1")
{
    protected override CustomerSession CreateRecord(string keyHash, byte[] protectedTicket, DateTimeOffset expiresAt, AuthenticationTicket ticket) =>
        new()
        {
            KeyHash = keyHash, ProtectedTicket = protectedTicket, ExpiresAt = expiresAt,
            UserId = Guid.TryParse(ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                ? userId : throw new InvalidOperationException("Vendor session has no valid user ID."),
            Portal = "Vendor", IssuedAt = ticket.Properties.IssuedUtc
        };
}
