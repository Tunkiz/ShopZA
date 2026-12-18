using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class VerificationResendLimiter(ShopZaDbContext db)
{
    public async Task<bool> AcquireAsync(CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                INSERT INTO identity."VerificationRateLimits" AS limits ("Id", "WindowStart", "Attempts")
                VALUES (2, clock_timestamp(), 1)
                ON CONFLICT ("Id") DO UPDATE SET
                    "WindowStart" = CASE WHEN limits."WindowStart" <= clock_timestamp() - interval '1 minute'
                        THEN clock_timestamp() ELSE limits."WindowStart" END,
                    "Attempts" = CASE WHEN limits."WindowStart" <= clock_timestamp() - interval '1 minute'
                        THEN 1 ELSE limits."Attempts" + 1 END
                WHERE limits."WindowStart" <= clock_timestamp() - interval '1 minute' OR limits."Attempts" < 30
                RETURNING "Attempts"
                """;
            return await command.ExecuteScalarAsync(cancellationToken) is not null;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
