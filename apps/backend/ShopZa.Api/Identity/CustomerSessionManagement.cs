using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class CustomerSessionManagement(
    ShopZaDbContext db,
    CustomerTicketStore customerTickets,
    VendorTicketStore vendorTickets,
    UserManager<ShopZaUser> users,
    ILogger<CustomerSessionManagement> logger)
{
    public async Task<SessionList?> ListAsync(Guid userId, string currentKey, CancellationToken cancellationToken)
    {
        await BackfillAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (await db.CustomerSessions.AnyAsync(row => row.Portal == null && row.ExpiresAt > now, cancellationToken))
            return null;

        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException("The authenticated customer no longer exists.");
        var stamp = await users.GetSecurityStampAsync(user);
        var rows = await db.CustomerSessions.AsNoTracking()
            .Where(row => row.UserId == userId && row.Portal == "Customer" && row.ExpiresAt > now)
            .OrderByDescending(row => row.IssuedAt)
            .ToListAsync(cancellationToken);
        var sessions = new List<SessionEntry>();
        var incomplete = await db.CustomerSessions.AnyAsync(row => row.Portal == "Unrecognized" && row.ExpiresAt > now, cancellationToken);
        foreach (var row in rows)
        {
            var ticket = customerTickets.TryRead(row.KeyHash, row.ProtectedTicket);
            if (ticket is null)
            {
                incomplete = true;
                logger.LogWarning("A customer session could not be read for session management");
                continue;
            }
            if (ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier) != userId.ToString() ||
                ticket.Principal.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType) != stamp ||
                ticket.Properties.ExpiresUtc is not { } ticketExpiry || ticketExpiry <= now)
                continue;
            ticket.Properties.Items.TryGetValue(CustomerSessionService.DeviceProperty, out var device);
            sessions.Add(new SessionEntry(row.KeyHash, row.IssuedAt, row.KeyHash == currentKey, device));
        }
        return new SessionList(sessions, incomplete);
    }

    public async Task<bool> RevokeAsync(Guid userId, string sessionId, string currentKey, CancellationToken cancellationToken)
    {
        if (sessionId == currentKey) return false;
        return await db.CustomerSessions
            .Where(row => row.KeyHash == sessionId && row.UserId == userId && row.Portal == "Customer")
            .ExecuteDeleteAsync(cancellationToken) != 0;
    }

    private async Task BackfillAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var rows = await db.CustomerSessions.FromSqlInterpolated($"""
            SELECT * FROM identity."CustomerSessions"
            WHERE "Portal" IS NULL AND "ExpiresAt" > {now}
            ORDER BY "KeyHash" LIMIT 100 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            var ticket = customerTickets.TryRead(row.KeyHash, row.ProtectedTicket);
            var portal = "Customer";
            if (ticket is null)
            {
                ticket = vendorTickets.TryRead(row.KeyHash, row.ProtectedTicket);
                portal = "Vendor";
            }
            if (ticket is null || !Guid.TryParse(ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            {
                logger.LogWarning("A legacy session could not be classified for session management");
                row.Portal = "Unrecognized";
                continue;
            }
            row.UserId = id;
            row.Portal = portal;
            row.IssuedAt = ticket.Properties.IssuedUtc;
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}

public sealed record SessionEntry(string Id, DateTimeOffset? IssuedAt, bool Current, string? Device);
public sealed record SessionList(IReadOnlyList<SessionEntry> Sessions, bool Incomplete);
