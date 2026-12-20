using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class AdminBootstrapService(
    ShopZaDbContext db,
    UserManager<ShopZaUser> users,
    IConfiguration configuration,
    ILogger<AdminBootstrapService> logger) : IAdminBootstrapService
{
    public async Task<string[]> CreateAsync(AdminBootstrapRequest request, string oneTimeSecret,
        Func<string, Task<string>> readAuthenticatorCode, CancellationToken cancellationToken)
    {
        VerifySecret(oneTimeSecret, configuration["AdminBootstrap:SecretHash"]);
        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        var email = request.Email.Trim();
        if (firstName.Length is 0 or > 100 || lastName.Length is 0 or > 100 ||
            !new EmailAddressAttribute().IsValid(email))
            throw new InvalidOperationException("A valid name and email address are required.");
        if (!int.TryParse(configuration["AdminBootstrap:MinimumPasswordLength"], out var minimumLength) ||
            minimumLength < users.Options.Password.RequiredLength || minimumLength > 128)
            throw new InvalidOperationException("An administrator minimum password length must be configured.");
        if (request.Password.Length < minimumLength || request.Password.Length > 128)
            throw new InvalidOperationException("The password does not meet the administrator password policy.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(90174202431715201)", cancellationToken);
        if (await db.AdminBootstraps.AnyAsync(cancellationToken) ||
            await (from userRole in db.UserRoles
                   join role in db.Roles on userRole.RoleId equals role.Id
                   where role.NormalizedName == "SUPERADMINISTRATOR" || role.NormalizedName == "ADMINISTRATOR"
                   select userRole.UserId).AnyAsync(cancellationToken))
            throw new InvalidOperationException("The initial administrator has already been created.");

        var now = DateTimeOffset.UtcNow;
        var user = new ShopZaUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
            Status = "Active",
            CreatedAt = now,
            UpdatedAt = now
        };
        EnsureSucceeded(await users.CreateAsync(user, request.Password));
        EnsureSucceeded(await users.AddToRoleAsync(user, "SuperAdministrator"));
        EnsureSucceeded(await users.ResetAuthenticatorKeyAsync(user));
        var key = await users.GetAuthenticatorKeyAsync(user)
            ?? throw new InvalidOperationException("An authenticator key could not be created.");
        var code = await readAuthenticatorCode(key);
        if (code.Length != 6 || !code.All(c => c is >= '0' and <= '9') ||
            !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code))
            throw new InvalidOperationException("The authenticator code was not valid; setup was not completed.");
        EnsureSucceeded(await users.SetTwoFactorEnabledAsync(user, true));

        var recoveryCodes = Enumerable.Range(0, 10).Select(_ => NewRecoveryCode()).ToArray();
        db.AdminMfaRecoveryCodes.AddRange(recoveryCodes.Select(recoveryCode => new AdminMfaRecoveryCode
        {
            UserId = user.Id,
            CodeHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(recoveryCode)))
        }));
        db.AdminBootstraps.Add(new AdminBootstrap { Id = 1, UserId = user.Id, CreatedAt = now });
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = user.Id,
            Event = "InitialAdministratorCreated",
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Initial administrator {UserId} created with MFA", user.Id);
        return recoveryCodes;
    }

    private static void VerifySecret(string supplied, string? configuredHash)
    {
        byte[] expected;
        byte[] secret;
        try
        {
            expected = Convert.FromBase64String(configuredHash ?? "");
            secret = Convert.FromBase64String(supplied);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Administrator setup secret is invalid or not configured.");
        }
        try
        {
            if (expected.Length != 32 || secret.Length != 32 ||
                !CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(secret)))
                throw new InvalidOperationException("Administrator setup secret is invalid or not configured.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }

    private static string NewRecoveryCode()
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = RandomNumberGenerator.GetBytes(16);
        var code = new char[26];
        var bitBuffer = 0;
        var bitsAvailable = 0;
        var index = 0;
        foreach (var value in bytes)
        {
            bitBuffer = (bitBuffer << 8) | value;
            bitsAvailable += 8;
            while (bitsAvailable >= 5)
            {
                bitsAvailable -= 5;
                code[index++] = alphabet[(bitBuffer >> bitsAvailable) & 31];
            }
        }
        if (bitsAvailable > 0) code[index] = alphabet[(bitBuffer << (5 - bitsAvailable)) & 31];
        CryptographicOperations.ZeroMemory(bytes);
        return new string(code);
    }
}
