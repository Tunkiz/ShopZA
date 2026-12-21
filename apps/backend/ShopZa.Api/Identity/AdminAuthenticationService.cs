using System.Buffers.Text;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class AdminAuthenticationService(
    ShopZaDbContext db,
    UserManager<ShopZaUser> users,
    SignInManager<ShopZaUser> signIn,
    IDataProtectionProvider protection,
    AdminAuthenticationSettings settings,
    ILogger<AdminAuthenticationService> logger)
{
    public const string SessionScheme = "ShopZa.AdminSession";
    public const string IssuanceScheme = "ShopZa.AdminSessionIssuance";
    private const string ChallengeCookie = "__Host-ShopZa.AdminChallenge";
    private static readonly ShopZaUser DummyUser = new();
    private static readonly string DummyHash = new PasswordHasher<ShopZaUser>()
        .HashPassword(DummyUser, Guid.NewGuid().ToString());

    public async Task<bool> BeginAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !await EligibleAsync(user))
        {
            _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Administrator sign-in rejected");
            return false;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var state = await LockStateAsync(user.Id, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (state.LockedUntil > now || await users.IsLockedOutAsync(user))
        {
            _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            return false;
        }
        ResetExpiredLockout(state, now);
        if (!await users.CheckPasswordAsync(user, password))
        {
            RecordFailure(state, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogWarning("Administrator sign-in rejected");
            return false;
        }

        var key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        db.AdminMfaChallenges.Add(new AdminMfaChallenge
        {
            KeyHash = Hash(key),
            UserId = user.Id,
            SecurityStamp = await users.GetSecurityStampAsync(user)
                ?? throw new InvalidOperationException("The administrator security stamp is missing."),
            ExpiresAt = now.AddMinutes(settings.ChallengeMinutes)
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        signIn.Context.Response.Cookies.Append(ChallengeCookie, key, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            MaxAge = TimeSpan.FromMinutes(settings.ChallengeMinutes)
        });
        return true;
    }

    public async Task<bool> CompleteAsync(string code, CancellationToken cancellationToken)
    {
        var key = signIn.Context.Request.Cookies[ChallengeCookie];
        if (string.IsNullOrEmpty(key) || key.Length > 128)
            return false;
        var hash = Hash(key);
        var challenge = await db.AdminMfaChallenges.SingleOrDefaultAsync(item => item.KeyHash == hash, cancellationToken);
        if (challenge is null || challenge.ExpiresAt <= DateTimeOffset.UtcNow)
            return false;
        var user = await users.FindByIdAsync(challenge.UserId.ToString());
        if (user is null || !await EligibleAsync(user) || challenge.SecurityStamp != await users.GetSecurityStampAsync(user))
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var state = await LockStateAsync(user.Id, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (state.LockedUntil > now || await users.IsLockedOutAsync(user))
            return false;
        ResetExpiredLockout(state, now);
        var recentCodes = GetRecentCodes(state, now);
        var authenticatorCode = code.Length == 6 && code.All(character => character is >= '0' and <= '9') &&
            !recentCodes.Any(used => CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(used.Code), Encoding.UTF8.GetBytes(code))) &&
            await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code);
        var recoveryCode = false;
        if (!authenticatorCode && code.Length == 26 && code.All(character => character is >= 'A' and <= 'Z' or >= '2' and <= '7'))
        {
            var recoveryHash = Hash(code);
            recoveryCode = await db.AdminMfaRecoveryCodes
                .Where(item => item.UserId == user.Id && item.CodeHash == recoveryHash)
                .ExecuteDeleteAsync(cancellationToken) == 1;
        }
        if (!authenticatorCode && !recoveryCode)
        {
            RecordFailure(state, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogWarning("Administrator two-step sign-in rejected");
            return false;
        }

        var consumed = await db.AdminMfaChallenges
            .Where(item => item.KeyHash == hash && item.ExpiresAt > now)
            .ExecuteDeleteAsync(cancellationToken);
        if (consumed != 1)
            return false;
        state.FailedCount = 0;
        state.LockedUntil = null;
        if (authenticatorCode)
        {
            recentCodes.Add(new UsedCode(code, now.AddMinutes(3)));
            state.ProtectedRecentCodes = protection.CreateProtector("ShopZa.AdminMfaReplay.v1")
                .Protect(JsonSerializer.Serialize(recentCodes));
            state.CodeReplayUntil = now.AddMinutes(3);
        }
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = user.Id,
            Event = recoveryCode ? "AdministratorRecoveryCodeUsed" : "AdministratorMfaVerified",
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var principal = await signIn.CreateUserPrincipalAsync(user);
        if (principal.Identity is not ClaimsIdentity identity)
            throw new InvalidOperationException("Administrator identity could not be created.");
        identity.AddClaim(new Claim(AdminAuthorizationPolicies.AuthenticationMethodsClaim, AdminAuthorizationPolicies.MultiFactorMethod));
        identity.AddClaim(new Claim(AdminSessionValidator.AccessVersionClaim,
            user.AdminAccessVersion.ToString(CultureInfo.InvariantCulture)));
        var properties = new AuthenticationProperties { IsPersistent = false };
        properties.Items[AdminSessionValidator.AbsoluteExpiryKey] =
            now.AddMinutes(settings.AbsoluteMinutes).ToString("O", CultureInfo.InvariantCulture);
        SessionCookieManager.SuppressPendingRefresh(signIn.Context);
        await signIn.Context.SignInAsync(IssuanceScheme, principal, properties);
        signIn.Context.Response.Cookies.Delete(ChallengeCookie, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/"
        });
        logger.LogInformation("Administrator session established for user {UserId}", user.Id);
        return true;
    }

    public async Task SignOutAsync()
    {
        var userId = users.GetUserId(signIn.Context.User);
        if (!Guid.TryParse(userId, out var actorId))
            throw new InvalidOperationException("The administrator session has no valid user ID.");
        await signIn.Context.SignOutAsync(SessionScheme);
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = actorId,
            Event = "AdministratorSignedOut",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Administrator session ended for user {UserId}", actorId);
    }

    private async Task<bool> EligibleAsync(ShopZaUser user)
    {
        if (user.Status != "Active" || user.AdminAccessDisabled || !user.EmailConfirmed || !user.TwoFactorEnabled)
            return false;
        var roles = await users.GetRolesAsync(user);
        return roles.Contains("Administrator") || roles.Contains("SuperAdministrator");
    }

    private async Task<AdminAuthenticationState> LockStateAsync(Guid userId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO identity.\"AdminAuthenticationStates\" (\"UserId\", \"FailedCount\") VALUES ({userId}, 0) ON CONFLICT (\"UserId\") DO NOTHING",
            cancellationToken);
        return await db.AdminAuthenticationStates.FromSqlInterpolated(
            $"SELECT * FROM identity.\"AdminAuthenticationStates\" WHERE \"UserId\" = {userId} FOR UPDATE")
            .SingleAsync(cancellationToken);
    }

    private static void ResetExpiredLockout(AdminAuthenticationState state, DateTimeOffset now)
    {
        if (state.LockedUntil is not null && state.LockedUntil <= now)
        {
            state.FailedCount = 0;
            state.LockedUntil = null;
        }
    }

    private void RecordFailure(AdminAuthenticationState state, DateTimeOffset now)
    {
        state.FailedCount++;
        if (state.FailedCount >= settings.FailedAttempts)
            state.LockedUntil = now.AddMinutes(settings.LockoutMinutes);
    }

    private List<UsedCode> GetRecentCodes(AdminAuthenticationState state, DateTimeOffset now)
    {
        if (state.ProtectedRecentCodes is null && state.CodeReplayUntil is null)
            return [];
        if (state.ProtectedRecentCodes is null || state.CodeReplayUntil is null)
            throw new InvalidOperationException("The administrator MFA replay state is invalid.");
        if (state.CodeReplayUntil <= now) return [];
        var json = protection.CreateProtector("ShopZa.AdminMfaReplay.v1").Unprotect(state.ProtectedRecentCodes);
        var codes = JsonSerializer.Deserialize<List<UsedCode>>(json)
            ?? throw new InvalidOperationException("The administrator MFA replay state is invalid.");
        return codes.Where(used => used.ExpiresAt > now).ToList();
    }

    private sealed record UsedCode(string Code, DateTimeOffset ExpiresAt);

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
