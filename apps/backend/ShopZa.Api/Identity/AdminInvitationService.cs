using System.Buffers.Text;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OtpNet;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class AdminInvitationService(
    ShopZaDbContext db,
    UserManager<ShopZaUser> users,
    ILookupNormalizer normalizer,
    IDataProtectionProvider protection,
    AdminInvitationSettings settings,
    ILogger<AdminInvitationService> logger)
{
    public const string MessageType = "AdministratorInvitation";
    public const string ProtectionPurpose = "ShopZa.AdminInvitation.v1";
    private const long AdministrationLock = 90174202431715201;

    public async Task<AdminInvitationResult> InviteAsync(Guid actorId, string securityStamp, int accessVersion,
        AdminInvitationRequest request, CancellationToken cancellationToken)
    {
        if (!settings.Enabled) return AdminInvitationResult.Disabled;
        var email = request.Email.Trim();
        if (!new EmailAddressAttribute().IsValid(email) || request.Role is not ("Administrator" or "SuperAdministrator"))
            return AdminInvitationResult.Invalid;
        var normalizedEmail = normalizer.NormalizeEmail(email)
            ?? throw new InvalidOperationException("The administrator email could not be normalized.");
        var reason = request.Reason.Trim();
        if (reason.Length is < 10 or > 1000) return AdminInvitationResult.Invalid;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_xact_lock({AdministrationLock})", cancellationToken);
        if (!await IsAuthorizedActorAsync(actorId, securityStamp, accessVersion, cancellationToken))
            return AdminInvitationResult.Forbidden;

        var now = DateTimeOffset.UtcNow;
        var existing = await db.AdminInvitations
            .Where(item => item.NormalizedEmail == normalizedEmail && item.AcceptedAt == null && item.RevokedAt == null)
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var existingUser = await users.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            var belongsToExpiredInvitation = existing is not null && existing.ExpiresAt <= now &&
                existing.EnrollingUserId == existingUser.Id && !existingUser.TwoFactorEnabled &&
                await users.GetRolesAsync(existingUser) is { Count: 0 };
            if (!belongsToExpiredInvitation) return AdminInvitationResult.AccountAlreadyExists;
        }

        var token = NewToken();
        var tokenHash = Hash(token);
        if (existing is not null)
        {
            if (existing.IsMfaRecovery || existing.ExpiresAt > now)
                return AdminInvitationResult.Conflict;
            if (existing.EnrollingUserId is { } pendingUserId)
            {
                var pendingUser = await users.FindByIdAsync(pendingUserId.ToString());
                if (pendingUser is not null)
                {
                    if (pendingUser.TwoFactorEnabled || await users.GetRolesAsync(pendingUser) is { Count: > 0 })
                        return AdminInvitationResult.Conflict;
                    existing.EnrollingUserId = null;
                    await db.SaveChangesAsync(cancellationToken);
                    EnsureSucceeded(await users.DeleteAsync(pendingUser));
                }
            }
            existing.Email = email;
            existing.Role = request.Role;
            existing.InvitedBy = actorId;
            existing.Reason = reason;
            existing.TokenHash = tokenHash;
            existing.CreatedAt = now;
            existing.ExpiresAt = now.AddHours(settings.LifetimeHours);
            existing.EnrollingUserId = null;
        }
        else
        {
            existing = new AdminInvitation
            {
                Email = email,
                NormalizedEmail = normalizedEmail,
                Role = request.Role,
                InvitedBy = actorId,
                Reason = reason,
                TokenHash = tokenHash,
                CreatedAt = now,
                ExpiresAt = now.AddHours(settings.LifetimeHours)
            };
            db.AdminInvitations.Add(existing);
        }
        AddInvitationMessage(existing.Id, email, token);
        AddAudit(actorId, existing.Id, "AdministratorInvitationCreated", reason, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Administrator invitation created by {ActorId} for invitation {InvitationId}", actorId, existing.Id);
        return AdminInvitationResult.Success;
    }

    public async Task<AdminInvitationResult> RequestMfaRecoveryAsync(Guid actorId, string securityStamp, int accessVersion,
        Guid targetId, string reason, CancellationToken cancellationToken)
    {
        if (!settings.Enabled) return AdminInvitationResult.Disabled;
        reason = reason.Trim();
        if (reason.Length is < 10 or > 1000) return AdminInvitationResult.Invalid;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_xact_lock({AdministrationLock})", cancellationToken);
        if (!await IsAuthorizedActorAsync(actorId, securityStamp, accessVersion, cancellationToken))
            return AdminInvitationResult.Forbidden;
        if (actorId == targetId) return AdminInvitationResult.SelfChange;
        var target = await db.Users.SingleOrDefaultAsync(user => user.Id == targetId, cancellationToken);
        if (target is null || target.Status != "Active" ||
            !(await HasRoleAsync(targetId, "ADMINISTRATOR", cancellationToken) ||
              await HasRoleAsync(targetId, "SUPERADMINISTRATOR", cancellationToken)))
            return AdminInvitationResult.NotFound;

        var isSuper = await HasRoleAsync(targetId, "SUPERADMINISTRATOR", cancellationToken);
        if (isSuper && !target.AdminAccessDisabled && target.EmailConfirmed && target.TwoFactorEnabled)
        {
            var activeSupers = await (from membership in db.UserRoles
                                      join role in db.Roles on membership.RoleId equals role.Id
                                      join user in db.Users on membership.UserId equals user.Id
                                      where role.NormalizedName == "SUPERADMINISTRATOR" &&
                                            user.Status == "Active" && !user.AdminAccessDisabled &&
                                            user.EmailConfirmed && user.TwoFactorEnabled
                                      select user.Id).Distinct().CountAsync(cancellationToken);
            if (activeSupers <= 1) return AdminInvitationResult.LastSuperAdministrator;
        }

        var normalizedEmail = target.NormalizedEmail
            ?? throw new InvalidOperationException("The administrator email could not be normalized.");
        var now = DateTimeOffset.UtcNow;
        var pending = await db.AdminInvitations
            .Where(item => item.TargetUserId == targetId && item.IsMfaRecovery &&
                item.AcceptedAt == null && item.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var invitation in pending) invitation.RevokedAt = now;

        target.AdminAccessDisabled = true;
        target.AdminAccessVersion = checked(target.AdminAccessVersion + 1);
        target.UpdatedAt = now;
        EnsureSucceeded(await users.SetTwoFactorEnabledAsync(target, false));
        EnsureSucceeded(await users.UpdateSecurityStampAsync(target));
        await db.AdminMfaRecoveryCodes.Where(code => code.UserId == targetId).ExecuteDeleteAsync(cancellationToken);

        var token = NewToken();
        var invitationRow = new AdminInvitation
        {
            Email = target.Email ?? throw new InvalidOperationException("The administrator email is missing."),
            NormalizedEmail = normalizedEmail,
            Role = isSuper ? "SuperAdministrator" : "Administrator",
            InvitedBy = actorId,
            TargetUserId = targetId,
            Reason = reason,
            TokenHash = Hash(token),
            CreatedAt = now,
            ExpiresAt = now.AddHours(settings.LifetimeHours),
            IsMfaRecovery = true
        };
        db.AdminInvitations.Add(invitationRow);
        AddInvitationMessage(invitationRow.Id, invitationRow.Email, token);
        AddAudit(actorId, targetId, "AdministratorMfaRecoveryRequested", reason, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogWarning("Administrator MFA recovery requested by {ActorId} for {TargetId}", actorId, targetId);
        return AdminInvitationResult.Success;
    }

    public async Task<AdminInvitationEnrollment?> BeginEnrollmentAsync(AdminInvitationEnrollmentRequest request,
        CancellationToken cancellationToken)
    {
        if (!settings.Enabled || !IsTokenFormatValid(request.Token)) return null;
        var tokenHash = Hash(request.Token);
        var invitation = await db.AdminInvitations.AsNoTracking()
            .SingleOrDefaultAsync(item => item.TokenHash == tokenHash, cancellationToken);
        if (invitation is null) return null;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_xact_lock({AdministrationLock})", cancellationToken);
        invitation = await LockInvitationAsync(invitation.Id, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (invitation is null || invitation.TokenHash != tokenHash ||
            invitation.AcceptedAt is not null || invitation.RevokedAt is not null ||
            invitation.ExpiresAt <= now) return null;
        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        if (firstName.Length is 0 or > 100 || lastName.Length is 0 or > 100 ||
            !settings.IsPasswordAllowed(request.Password, invitation.Email))
            return null;

        ShopZaUser user;
        if (invitation.EnrollingUserId is { } userId)
        {
            user = await users.FindByIdAsync(userId.ToString())
                ?? throw new InvalidOperationException("The administrator enrollment account is missing.");
            if (user.FirstName != firstName || user.LastName != lastName ||
                !await users.CheckPasswordAsync(user, request.Password))
                return null;
        }
        else if (invitation.TargetUserId is { } targetId)
        {
            user = await users.FindByIdAsync(targetId.ToString())
                ?? throw new InvalidOperationException("The administrator recovery account is missing.");
            if (user.Status != "Active" || !user.AdminAccessDisabled || user.TwoFactorEnabled ||
                !await users.CheckPasswordAsync(user, request.Password))
                return null;
            EnsureSucceeded(await users.ResetAuthenticatorKeyAsync(user));
            invitation.EnrollingUserId = user.Id;
        }
        else
        {
            var existing = await users.FindByEmailAsync(invitation.Email);
            if (existing is not null) return null;
            user = new ShopZaUser
            {
                UserName = invitation.Email,
                Email = invitation.Email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                Status = "Active",
                CreatedAt = now,
                UpdatedAt = now
            };
            var creation = await users.CreateAsync(user, request.Password);
            if (!creation.Succeeded) return null;
            EnsureSucceeded(await users.ResetAuthenticatorKeyAsync(user));
            invitation.EnrollingUserId = user.Id;
        }

        var secret = await users.GetAuthenticatorKeyAsync(user)
            ?? throw new InvalidOperationException("An administrator authenticator key could not be created.");
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AdminInvitationEnrollment(invitation.Email, invitation.Role, secret);
    }

    public async Task<string[]?> CompleteEnrollmentAsync(AdminInvitationConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        if (!settings.Enabled || !IsTokenFormatValid(request.Token)) return null;
        var tokenHash = Hash(request.Token);
        var invitation = await db.AdminInvitations.AsNoTracking()
            .SingleOrDefaultAsync(item => item.TokenHash == tokenHash, cancellationToken);
        if (invitation is null) return null;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_xact_lock({AdministrationLock})", cancellationToken);
        invitation = await LockInvitationAsync(invitation.Id, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (invitation is null || invitation.TokenHash != tokenHash ||
            invitation.AcceptedAt is not null || invitation.RevokedAt is not null ||
            invitation.ExpiresAt <= now || invitation.EnrollingUserId is not { } userId ||
            request.Code.Length != 6 || !request.Code.All(char.IsAsciiDigit))
            return null;

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !await users.VerifyTwoFactorTokenAsync(user,
                users.Options.Tokens.AuthenticatorTokenProvider, request.Code))
            return null;

        var roles = await users.GetRolesAsync(user);
        if (invitation.IsMfaRecovery)
        {
            if (!roles.Contains(invitation.Role) || user.Status != "Active" || !user.AdminAccessDisabled)
                return null;
        }
        else if (roles.Count != 0 || !string.Equals(user.NormalizedEmail, invitation.NormalizedEmail, StringComparison.Ordinal))
            return null;

        var state = await LockAuthenticationStateAsync(user.Id, cancellationToken);
        var existingCodes = ReadRecentCodes(state, now);
        if (existingCodes.Any(item => item.Code == request.Code))
            return null;
        var recoveryCodes = Enumerable.Range(0, 10)
            .Select(_ => Base32Encoding.ToString(RandomNumberGenerator.GetBytes(16)).TrimEnd('='))
            .ToArray();
        db.AdminMfaRecoveryCodes.AddRange(recoveryCodes.Select(code =>
            new AdminMfaRecoveryCode { UserId = user.Id, CodeHash = Hash(code) }));

        EnsureSucceeded(await users.SetTwoFactorEnabledAsync(user, true));
        if (!invitation.IsMfaRecovery)
            EnsureSucceeded(await users.AddToRoleAsync(user, invitation.Role));
        user.AdminAccessDisabled = false;
        user.AdminAccessVersion = checked(user.AdminAccessVersion + 1);
        user.UpdatedAt = now;
        EnsureSucceeded(await users.UpdateSecurityStampAsync(user));
        state.FailedCount = 0;
        state.LockedUntil = null;
        existingCodes.Add(new UsedCode(request.Code, now.AddMinutes(3)));
        state.ProtectedRecentCodes = protection.CreateProtector("ShopZa.AdminMfaReplay.v1")
            .Protect(JsonSerializer.Serialize(existingCodes));
        state.CodeReplayUntil = now.AddMinutes(3);
        invitation.AcceptedAt = now;
        var eventType = invitation.IsMfaRecovery
            ? "AdministratorMfaRecoveryCompleted" : "AdministratorInvitationAccepted";
        AddAudit(user.Id, user.Id, eventType, invitation.Reason, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Administrator MFA enrollment completed for {UserId}", user.Id);
        return recoveryCodes;
    }

    private async Task<bool> IsAuthorizedActorAsync(Guid actorId, string securityStamp, int accessVersion,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == actorId, cancellationToken);
        return actor is not null && actor.Status == "Active" && !actor.AdminAccessDisabled &&
            actor.EmailConfirmed && actor.TwoFactorEnabled && actor.SecurityStamp == securityStamp &&
            actor.AdminAccessVersion == accessVersion &&
            await HasRoleAsync(actorId, "SUPERADMINISTRATOR", cancellationToken);
    }

    private Task<bool> HasRoleAsync(Guid userId, string roleName, CancellationToken cancellationToken) =>
        (from membership in db.UserRoles
         join role in db.Roles on membership.RoleId equals role.Id
         where membership.UserId == userId && role.NormalizedName == roleName
         select membership.UserId).AnyAsync(cancellationToken);

    private async Task<AdminInvitation?> LockInvitationAsync(Guid id, CancellationToken cancellationToken) =>
        (await db.AdminInvitations.FromSqlInterpolated(
            $"SELECT * FROM identity.\"AdminInvitations\" WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(cancellationToken)).SingleOrDefault();

    private async Task<AdminAuthenticationState> LockAuthenticationStateAsync(Guid userId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO identity.\"AdminAuthenticationStates\" (\"UserId\", \"FailedCount\") VALUES ({userId}, 0) ON CONFLICT (\"UserId\") DO NOTHING",
            cancellationToken);
        return await db.AdminAuthenticationStates.FromSqlInterpolated(
            $"SELECT * FROM identity.\"AdminAuthenticationStates\" WHERE \"UserId\" = {userId} FOR UPDATE")
            .SingleAsync(cancellationToken);
    }

    private List<UsedCode> ReadRecentCodes(AdminAuthenticationState state, DateTimeOffset now)
    {
        if (state.ProtectedRecentCodes is null && state.CodeReplayUntil is null) return [];
        if (state.ProtectedRecentCodes is null || state.CodeReplayUntil is null)
            throw new InvalidOperationException("The administrator MFA replay state is invalid.");
        if (state.CodeReplayUntil <= now) return [];
        var json = protection.CreateProtector("ShopZa.AdminMfaReplay.v1").Unprotect(state.ProtectedRecentCodes);
        return JsonSerializer.Deserialize<List<UsedCode>>(json)
            ?? throw new InvalidOperationException("The administrator MFA replay state is invalid.");
    }

    private void AddInvitationMessage(Guid invitationId, string email, string token)
    {
        var protectedToken = protection.CreateProtector(ProtectionPurpose).Protect(token);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = MessageType,
            Payload = JsonSerializer.Serialize(new AdminInvitationMessage(invitationId, email, protectedToken))
        });
    }

    private void AddAudit(Guid actorId, Guid targetId, string eventName, string reason, DateTimeOffset now) =>
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = actorId,
            TargetId = targetId,
            Event = eventName,
            Reason = reason,
            CreatedAt = now
        });

    private static bool IsTokenFormatValid(string token) => token.Length is >= 40 and <= 128 &&
        token.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }

    private sealed record UsedCode(string Code, DateTimeOffset ExpiresAt);
}

public sealed record AdminInvitationEnrollment(string Email, string Role, string AuthenticatorKey);

public sealed record AdminInvitationMessage(Guid InvitationId, string Email, string ProtectedToken);

public enum AdminInvitationResult
{
    Success, Disabled, Invalid, AccountAlreadyExists, Conflict, Forbidden, NotFound,
    SelfChange, LastSuperAdministrator
}
