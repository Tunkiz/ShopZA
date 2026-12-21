using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class VendorRegistrationService(
    UserManager<ShopZaUser> users,
    ShopZaDbContext db,
    IDataProtectionProvider protection) : IVendorRegistrationService
{
    public const string TokenProvider = "VendorRegistrationEmail";
    public const string TokenPurpose = "VendorRegistrationEmail";
    public const string MessageType = "Identity.VendorRegistrationVerificationRequested";
    public const string ProtectionPurpose = "ShopZa.VendorRegistrationOutbox.v1";

    public async Task<IReadOnlyList<string>> RegisterAsync(
        RegisterVendorRequest request, VendorRegistrationPolicy policy, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var email = request.Email.Trim();
        var user = new ShopZaUser
        {
            UserName = email, Email = email, FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(), Status = "Active", CreatedAt = now, UpdatedAt = now
        };
        var errors = new List<string>();
        foreach (var validator in users.PasswordValidators)
            errors.AddRange((await validator.ValidateAsync(users, user, request.Password)).Errors.Select(error => error.Description));
        if (errors.Count != 0) return errors;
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
                if (result.Errors.All(error => error.Code is "DuplicateEmail" or "DuplicateUserName")) return [];
                return result.Errors.Select(error => error.Description).ToArray();
            }
            if (!(await users.AddToRoleAsync(user, "Customer")).Succeeded)
                throw new InvalidOperationException("The Customer role could not be assigned.");
            db.VendorRegistrations.Add(new VendorRegistration
            {
                UserId = user.Id, TermsUrl = policy.TermsUrl.AbsoluteUri, TermsVersion = policy.TermsVersion,
                PrivacyUrl = policy.PrivacyUrl.AbsoluteUri, PrivacyVersion = policy.PrivacyVersion,
                ConsentText = policy.ConsentText, ConsentVersion = policy.ConsentVersion, AcceptedAt = now
            });
            await QueueAsync(user);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return [];
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UserNameIndex" or "EmailIndex"
        })
        {
            await transaction.RollbackAsync(cancellationToken);
            return [];
        }
    }

    public async Task ResendAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = users.NormalizeEmail(email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = (await db.Users.FromSqlInterpolated($"""
            SELECT * FROM identity."Users" WHERE "NormalizedEmail" = {normalized} FOR UPDATE
            """).ToListAsync(cancellationToken)).SingleOrDefault();
        if (user is not null && user.Status == "Active" && !user.EmailConfirmed &&
            await db.VendorRegistrations.AnyAsync(registration => registration.UserId == user.Id, cancellationToken))
        {
            var lookup = JsonSerializer.Serialize(new { UserId = user.Id });
            var pending = await db.OutboxMessages.AnyAsync(message => message.Type == MessageType &&
                message.ProcessedAt == null && EF.Functions.JsonContains(message.Payload, lookup), cancellationToken);
            if (!pending)
            {
                await QueueAsync(user);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> VerifyAsync(VerifyVendorEmailRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId is null || request.UserId == Guid.Empty ||
            !EmailVerificationCode.TryDecodeIdentityToken(request.Token, out var token))
            return false;
        var userId = request.UserId.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = (await db.Users.FromSqlInterpolated($"""
            SELECT * FROM identity."Users" WHERE "Id" = {userId} FOR UPDATE
            """).ToListAsync(cancellationToken)).SingleOrDefault();
        if (user is null || user.Status != "Active" || user.EmailConfirmed ||
            !await db.VendorRegistrations.AnyAsync(registration => registration.UserId == userId, cancellationToken) ||
            !await users.VerifyUserTokenAsync(user, TokenProvider, TokenPurpose, token))
            return false;

        user.EmailConfirmed = true;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        if (!(await users.UpdateAsync(user)).Succeeded)
            throw new InvalidOperationException("The vendor email could not be confirmed.");
        if (!(await users.AddToRoleAsync(user, "VendorApplicant")).Succeeded)
            throw new InvalidOperationException("The vendor applicant role could not be assigned.");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO identity."VendorRoleRequests" ("UserId", "Status", "RequestedAt")
            VALUES ({userId}, {"Pending"}, {user.UpdatedAt})
            ON CONFLICT ("UserId") DO NOTHING
            """, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task QueueAsync(ShopZaUser user)
    {
        var token = await users.GenerateUserTokenAsync(user, TokenProvider, TokenPurpose);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = MessageType,
            Payload = JsonSerializer.Serialize(new VendorRegistrationMessage(
                user.Id, protection.CreateProtector(ProtectionPurpose).Protect(token)))
        });
    }
}

public sealed record VendorRegistrationMessage(Guid UserId, string ProtectedToken);
