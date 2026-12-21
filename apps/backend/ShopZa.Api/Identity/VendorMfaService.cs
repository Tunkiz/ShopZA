using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OtpNet;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class VendorMfaService(
    ShopZaDbContext db,
    UserManager<ShopZaUser> users,
    SignInManager<ShopZaUser> signIn,
    IDataProtectionProvider protection,
    VendorMfaSettings settings,
    ILogger<VendorMfaService> logger)
{
    public const string AuthenticationClaim = "shopza_vendor_mfa";
    private const string ChallengeCookie = "__Host-ShopZa.VendorChallenge";
    private const string KeyPurpose = "ShopZa.VendorMfaKey.v1";

    public async Task<bool> IsEnrolledAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.VendorMfaStates.AnyAsync(state => state.UserId == userId && state.ProtectedKey != null, cancellationToken);

    public async Task<Guid?> GenerationAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.VendorMfaStates.Where(state => state.UserId == userId && state.ProtectedKey != null)
            .Select(state => state.Generation).SingleOrDefaultAsync(cancellationToken);

    public async Task CreateChallengeAsync(ShopZaUser user, CancellationToken cancellationToken)
    {
        var key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        db.VendorMfaChallenges.Add(new VendorMfaChallenge
        {
            KeyHash = Hash(key), UserId = user.Id,
            SecurityStamp = await users.GetSecurityStampAsync(user)
                ?? throw new InvalidOperationException("The vendor security stamp is missing."),
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(settings.ChallengeMinutes)
        });
        await db.SaveChangesAsync(cancellationToken);
        signIn.Context.Response.Cookies.Append(ChallengeCookie, key, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/",
            MaxAge = TimeSpan.FromMinutes(settings.ChallengeMinutes)
        });
    }

    public async Task<(ShopZaUser User, Guid Generation)?> CompleteChallengeAsync(string code, CancellationToken cancellationToken)
    {
        var key = signIn.Context.Request.Cookies[ChallengeCookie];
        if (string.IsNullOrEmpty(key) || key.Length > 128) return null;
        var hash = Hash(key);
        var challenge = await db.VendorMfaChallenges.AsNoTracking().SingleOrDefaultAsync(item => item.KeyHash == hash, cancellationToken);
        if (challenge is null || challenge.ExpiresAt <= DateTimeOffset.UtcNow) return null;
        var user = await users.FindByIdAsync(challenge.UserId.ToString());
        if (user is null || !await VendorAuthenticationService.IsEligibleAsync(users, user) ||
            challenge.SecurityStamp != await users.GetSecurityStampAsync(user))
            return null;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var state = await LockStateAsync(user.Id, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (state.ProtectedKey is null || state.Generation is null || state.LockedUntil > now || await users.IsLockedOutAsync(user)) return null;
        ResetLockout(state, now);
        var validTotp = TryVerify(state.ProtectedKey, code, state.LastAcceptedStep, user.Id, out var step);
        var validRecovery = false;
        if (!validTotp && code.Length == 26 && code.All(character => char.IsAsciiLetterOrDigit(character)))
        {
            var recoveryHash = Hash(code.ToUpperInvariant());
            validRecovery = await db.VendorMfaRecoveryCodes
                .Where(item => item.UserId == user.Id && item.CodeHash == recoveryHash)
                .ExecuteDeleteAsync(cancellationToken) == 1;
        }
        if (!validTotp && !validRecovery)
        {
            RecordFailure(state, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogWarning("Vendor two-step sign-in rejected");
            return null;
        }
        var consumed = await db.VendorMfaChallenges.Where(item => item.KeyHash == hash && item.ExpiresAt > now)
            .ExecuteDeleteAsync(cancellationToken);
        if (consumed != 1) return null;
        if (validTotp) state.LastAcceptedStep = step;
        state.FailedCount = 0;
        state.LockedUntil = null;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        signIn.Context.Response.Cookies.Delete(ChallengeCookie, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/"
        });
        return (user, state.Generation.Value);
    }

    public async Task<string?> BeginEnrollmentAsync(Guid userId, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !await VendorAuthenticationService.IsEligibleAsync(users, user) ||
            !(await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)).Succeeded)
            return null;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var state = await LockStateAsync(userId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (state.LockedUntil > now) return null;
        ResetLockout(state, now);
        var secret = RandomNumberGenerator.GetBytes(20);
        try
        {
            state.ProtectedPendingKey = protection.CreateProtector(KeyPurpose, userId.ToString()).Protect(secret);
            state.PendingExpiresAt = now.AddMinutes(settings.EnrollmentMinutes);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Base32Encoding.ToString(secret);
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    public async Task<string[]?> ConfirmEnrollmentAsync(Guid userId, string code, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var state = await LockStateAsync(userId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (state.ProtectedPendingKey is null || state.PendingExpiresAt is null ||
            state.PendingExpiresAt <= now || state.LockedUntil > now) return null;
        ResetLockout(state, now);
        if (!TryVerify(state.ProtectedPendingKey, code, null, userId, out var step))
        {
            RecordFailure(state, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }
        var recoveryCodes = Enumerable.Range(0, 10)
            .Select(_ => Base32Encoding.ToString(RandomNumberGenerator.GetBytes(16)).TrimEnd('=')).ToArray();
        await db.VendorMfaRecoveryCodes.Where(item => item.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        db.VendorMfaRecoveryCodes.AddRange(recoveryCodes.Select(value =>
            new VendorMfaRecoveryCode { UserId = userId, CodeHash = Hash(value) }));
        state.ProtectedKey = state.ProtectedPendingKey;
        state.ProtectedPendingKey = null;
        state.PendingExpiresAt = null;
        state.LastAcceptedStep = step;
        state.FailedCount = 0;
        state.LockedUntil = null;
        state.Generation = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Vendor MFA enrolled for user {UserId}", userId);
        return recoveryCodes;
    }

    private async Task<VendorMfaState> LockStateAsync(Guid userId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO identity.\"VendorMfaStates\" (\"UserId\", \"FailedCount\") VALUES ({userId}, 0) ON CONFLICT (\"UserId\") DO NOTHING",
            cancellationToken);
        return await db.VendorMfaStates.FromSqlInterpolated(
            $"SELECT * FROM identity.\"VendorMfaStates\" WHERE \"UserId\" = {userId} FOR UPDATE").SingleAsync(cancellationToken);
    }

    private bool TryVerify(byte[] protectedKey, string code, long? lastStep, Guid userId, out long step)
    {
        step = 0;
        if (code.Length != 6 || !code.All(character => character is >= '0' and <= '9')) return false;
        var key = protection.CreateProtector(KeyPurpose, userId.ToString()).Unprotect(protectedKey);
        try
        {
            return new Totp(key).VerifyTotp(code, out step, new VerificationWindow(previous: 1, future: 1)) &&
                (lastStep is null || step > lastStep);
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    private void ResetLockout(VendorMfaState state, DateTimeOffset now)
    {
        if (state.LockedUntil is not null && state.LockedUntil <= now)
        {
            state.FailedCount = 0;
            state.LockedUntil = null;
        }
    }

    private void RecordFailure(VendorMfaState state, DateTimeOffset now)
    {
        state.FailedCount++;
        if (state.FailedCount >= settings.FailedAttempts)
            state.LockedUntil = now.AddMinutes(settings.LockoutMinutes);
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
