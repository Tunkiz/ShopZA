using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class RegistrationService(
    UserManager<ShopZaUser> users,
    ShopZaDbContext db,
    NumericVerificationCodes codes) : IRegistrationService
{
    public const string VerificationMessageType = "Identity.EmailVerificationRequested";

    public async Task<IReadOnlyList<string>> RegisterAsync(
        RegisterCustomerRequest request, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var email = request.Email.Trim();
        var user = new ShopZaUser
        {
            UserName = email,
            Email = email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Status = "Active",
            CreatedAt = now,
            UpdatedAt = now
        };

        var passwordErrors = new List<string>();
        foreach (var validator in users.PasswordValidators)
        {
            var validation = await validator.ValidateAsync(users, user, request.Password);
            passwordErrors.AddRange(validation.Errors.Select(error => error.Description));
        }
        if (passwordErrors.Count > 0)
            return passwordErrors;

        if (await users.FindByEmailAsync(email) is not null)
        {
            _ = users.PasswordHasher.HashPassword(user, request.Password);
            return [];
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded)
            {
                if (result.Errors.All(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
                    return [];
                return result.Errors.Select(error => error.Description).ToArray();
            }

            var roleResult = await users.AddToRoleAsync(user, "Customer");
            if (!roleResult.Succeeded)
                throw new InvalidOperationException("The Customer role could not be assigned.");

            db.OutboxMessages.Add(new OutboxMessage
            {
                Type = VerificationMessageType,
                Payload = JsonSerializer.Serialize(new VerificationMessage(user.Id))
            });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return [];
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "UserNameIndex" or "EmailIndex"
        })
        {
            await transaction.RollbackAsync(cancellationToken);
            return [];
        }
    }

    public async Task<int?> ResendVerificationAsync(string email, CancellationToken cancellationToken)
    {
        var normalizedEmail = users.NormalizeEmail(email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var key = codes.HashEmail(normalizedEmail);
        var reserved = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO identity."VerificationResendCooldowns" AS cooldown ("EmailKey", "NextAllowedAt")
            VALUES ({key}, clock_timestamp() + interval '60 seconds')
            ON CONFLICT ("EmailKey") DO UPDATE SET "NextAllowedAt" = clock_timestamp() + interval '60 seconds'
            WHERE cooldown."NextAllowedAt" <= clock_timestamp()
            """, cancellationToken);
        if (reserved == 0)
        {
            var remaining = await db.Database.SqlQuery<int>($"""
                SELECT GREATEST(1, CEIL(EXTRACT(EPOCH FROM ("NextAllowedAt" - clock_timestamp())))::int) AS "Value"
                FROM identity."VerificationResendCooldowns" WHERE "EmailKey" = {key}
                """).SingleAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return remaining;
        }
        await db.Database.ExecuteSqlRawAsync("""
            DELETE FROM identity."VerificationResendCooldowns" WHERE "EmailKey" IN (
                SELECT "EmailKey" FROM identity."VerificationResendCooldowns"
                WHERE "NextAllowedAt" < clock_timestamp() - interval '1 day'
                LIMIT 5 FOR UPDATE SKIP LOCKED)
            """, cancellationToken);
        var matches = await db.Users.FromSqlInterpolated($"""
            SELECT * FROM identity."Users" WHERE "NormalizedEmail" = {normalizedEmail} FOR UPDATE
            """).ToListAsync(cancellationToken);
        var user = matches.SingleOrDefault();
        if (user is not null && !user.EmailConfirmed &&
            !await db.VendorRegistrations.AnyAsync(registration => registration.UserId == user.Id, cancellationToken))
        {
            var payload = JsonSerializer.Serialize(new VerificationMessage(user.Id));
            var type = VerificationMessageType;
            var existing = await db.OutboxMessages.FromSqlInterpolated($"""
                SELECT * FROM platform."OutboxMessages"
                WHERE "Type" = {type} AND "Payload" = CAST({payload} AS jsonb)
                  AND "ProcessedAt" IS NULL
                """).AnyAsync(cancellationToken);
            if (!existing)
            {
                db.OutboxMessages.Add(new OutboxMessage { Type = type, Payload = payload });
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        await transaction.CommitAsync(cancellationToken);
        return null;
    }

    public async Task<bool> VerifyEmailAsync(VerifyEmailRequest request)
    {
        if (NumericVerificationCodes.IsNumericCode(request.Token))
            return await VerifyNumericCodeAsync(request);

        Guid userId;
        string token;
        if (request.Token.Contains('.', StringComparison.Ordinal))
        {
            if (!EmailVerificationCode.TryDecode(request.Token, out var codeUserId, out token) ||
                (request.UserId is Guid suppliedUserId && suppliedUserId != codeUserId))
            {
                return false;
            }

            userId = codeUserId;
        }
        else
        {
            if (request.UserId is not Guid legacyUserId ||
                !EmailVerificationCode.TryDecodeIdentityToken(request.Token, out token))
            {
                return false;
            }

            userId = legacyUserId;
        }

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || user.EmailConfirmed ||
            await db.VendorRegistrations.AnyAsync(registration => registration.UserId == userId))
            return false;

        user.UpdatedAt = DateTimeOffset.UtcNow;
        var result = await users.ConfirmEmailAsync(user, token);
        return result.Succeeded;
    }

    private async Task<bool> VerifyNumericCodeAsync(VerifyEmailRequest request)
    {
        var hash = codes.Hash(request.Token);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var matches = await db.EmailVerifications.FromSqlInterpolated($"""
            SELECT * FROM identity."EmailVerifications"
            WHERE "CodeHash" = {hash} FOR UPDATE
            """).ToListAsync();
        var code = matches.SingleOrDefault();
        if (code is null || code.UsedAt.HasValue || code.ExpiresAt <= DateTimeOffset.UtcNow ||
            await db.VendorRegistrations.AnyAsync(registration => registration.UserId == code.UserId) ||
            (request.UserId.HasValue && request.UserId != code.UserId))
            return false;

        var now = DateTimeOffset.UtcNow;
        var stamp = Guid.NewGuid().ToString();
        var updated = await db.Users.Where(user => user.Id == code.UserId && !user.EmailConfirmed)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.EmailConfirmed, true)
                .SetProperty(user => user.UpdatedAt, now)
                .SetProperty(user => user.ConcurrencyStamp, stamp));
        code.UsedAt = now;
        code.ProtectedCode = string.Empty;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return updated == 1;
    }
}

public sealed record VerificationMessage(Guid UserId);
