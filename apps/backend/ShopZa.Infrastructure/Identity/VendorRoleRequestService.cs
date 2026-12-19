using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class VendorRoleRequestService(
    ShopZaDbContext db,
    UserManager<ShopZaUser> users,
    ILogger<VendorRoleRequestService> logger) : IVendorRoleRequestService
{
    public async Task<bool> RequestAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var matches = await db.Users.FromSqlInterpolated($"""
            SELECT * FROM identity."Users" WHERE "Id" = {userId} FOR UPDATE
            """).ToListAsync(cancellationToken);
        var user = matches.SingleOrDefault();
        if (user is null || user.Status != "Active" || !user.EmailConfirmed ||
            !await users.IsInRoleAsync(user, "Customer"))
            return false;

        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO identity."VendorRoleRequests" ("UserId", "Status", "RequestedAt")
            VALUES ({userId}, {"Pending"}, {DateTimeOffset.UtcNow})
            ON CONFLICT ("UserId") DO NOTHING
            """, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (inserted == 1)
            logger.LogInformation("Vendor role requested by user {UserId}", userId);
        return true;
    }
}
