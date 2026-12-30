using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Uploads;

public sealed class UploadRateLimiter(ShopZaDbContext db)
{
    public async Task<bool> AcquireAsync(Guid userId, CancellationToken cancellationToken)
    {
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO platform."UploadRateLimits" AS limits ("UserId", "WindowStart", "Attempts")
            VALUES ({userId}, clock_timestamp(), 1)
            ON CONFLICT ("UserId") DO UPDATE SET
                "WindowStart" = CASE WHEN limits."WindowStart" <= clock_timestamp() - interval '1 minute'
                    THEN clock_timestamp() ELSE limits."WindowStart" END,
                "Attempts" = CASE WHEN limits."WindowStart" <= clock_timestamp() - interval '1 minute'
                    THEN 1 ELSE limits."Attempts" + 1 END
            WHERE limits."WindowStart" <= clock_timestamp() - interval '1 minute' OR limits."Attempts" < 30
            """, cancellationToken);
        return changed == 1;
    }
}
