using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class AdminUserManagementService(
    ShopZaDbContext db,
    ILogger<AdminUserManagementService> logger) : IAdminUserManagementService
{
    private const int PageSize = 50;

    public async Task<AdminUsersPage> ListAsync(Guid actorId, bool canManage, int page, CancellationToken cancellationToken)
    {
        var administratorIds = from membership in db.UserRoles
                               join role in db.Roles on membership.RoleId equals role.Id
                               where role.NormalizedName == "ADMINISTRATOR" || role.NormalizedName == "SUPERADMINISTRATOR"
                               select membership.UserId;
        var superAdministratorIds = from membership in db.UserRoles
                                    join role in db.Roles on membership.RoleId equals role.Id
                                    where role.NormalizedName == "SUPERADMINISTRATOR"
                                    select membership.UserId;
        var usersQuery = from user in db.Users.AsNoTracking()
                         where administratorIds.Contains(user.Id)
                         orderby user.NormalizedEmail, user.Id
                         select new
                         {
                             user.Id, user.FirstName, user.LastName, user.Email, user.Status,
                             user.AdminAccessDisabled, user.TwoFactorEnabled,
                             IsSuper = superAdministratorIds.Contains(user.Id)
                         };
        var rows = await usersQuery.Skip((page - 1) * PageSize).Take(PageSize + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > PageSize;
        var visible = rows.Take(PageSize).ToArray();
        var ids = visible.Select(user => user.Id).ToArray();
        var lastSignIns = await db.AdminSecurityEvents.AsNoTracking()
            .Where(item => ids.Contains(item.ActorId) && item.Event == "AdministratorMfaVerified")
            .GroupBy(item => item.ActorId)
            .Select(group => new { UserId = group.Key, Last = group.Max(item => item.CreatedAt) })
            .ToDictionaryAsync(item => item.UserId, item => item.Last, cancellationToken);
        var invitations = canManage
            ? await db.AdminInvitations.AsNoTracking()
                .Where(invitation => invitation.AcceptedAt == null && invitation.RevokedAt == null &&
                    invitation.ExpiresAt > DateTimeOffset.UtcNow && !invitation.IsMfaRecovery)
                .OrderBy(invitation => invitation.ExpiresAt)
                .Take(PageSize)
                .Select(invitation => new AdminInvitationSummary(
                    invitation.Id, invitation.Email, invitation.Role, invitation.ExpiresAt))
                .ToListAsync(cancellationToken)
            : [];
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = actorId,
            Event = "AdministratorUsersViewed",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        return new AdminUsersPage(visible.Select(user => new AdminUserSummary(
            user.Id, user.FirstName, user.LastName, user.Email,
            user.IsSuper ? "SuperAdministrator" : "Administrator", user.TwoFactorEnabled,
            user.Status != "Active" ? user.Status : user.AdminAccessDisabled ? "Disabled" : "Active",
            lastSignIns.TryGetValue(user.Id, out var last) ? last : null, user.Id == actorId, user.Status == "Active")).ToArray(),
            invitations, page, hasMore, canManage);
    }

    public async Task<AdminAccessChangeResult> SetDisabledAsync(Guid actorId, string securityStamp, int accessVersion,
        Guid targetId, bool disabled, string reason, CancellationToken cancellationToken)
    {
        reason = reason.Trim();
        if (reason.Length is < 10 or > 1000)
            throw new ArgumentException("The audit reason must be between 10 and 1000 characters.", nameof(reason));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(90174202431715201)", cancellationToken);

        if (!await IsAuthorizedActorAsync(actorId, securityStamp, accessVersion, cancellationToken))
            return AdminAccessChangeResult.Forbidden;
        if (actorId == targetId)
            return AdminAccessChangeResult.SelfChange;

        var target = await db.Users.SingleOrDefaultAsync(user => user.Id == targetId, cancellationToken);
        if (target is null || !(await HasRoleAsync(targetId, "ADMINISTRATOR", cancellationToken) ||
            await HasRoleAsync(targetId, "SUPERADMINISTRATOR", cancellationToken)))
            return AdminAccessChangeResult.NotFound;
        if (target.AdminAccessDisabled == disabled)
            return AdminAccessChangeResult.Success;

        if (disabled && target.Status == "Active" && target.EmailConfirmed && target.TwoFactorEnabled &&
            await HasRoleAsync(targetId, "SUPERADMINISTRATOR", cancellationToken))
        {
            var activeSuperCount = await (from membership in db.UserRoles
                                          join role in db.Roles on membership.RoleId equals role.Id
                                          join user in db.Users on membership.UserId equals user.Id
                                          where role.NormalizedName == "SUPERADMINISTRATOR" &&
                                                user.Status == "Active" && !user.AdminAccessDisabled &&
                                                user.EmailConfirmed && user.TwoFactorEnabled
                                          select user.Id).Distinct().CountAsync(cancellationToken);
            if (activeSuperCount <= 1)
                return AdminAccessChangeResult.LastSuperAdministrator;
        }

        target.AdminAccessDisabled = disabled;
        target.AdminAccessVersion = checked(target.AdminAccessVersion + 1);
        target.UpdatedAt = DateTimeOffset.UtcNow;
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = actorId,
            TargetId = targetId,
            Event = disabled ? "AdministratorAccessDisabled" : "AdministratorAccessEnabled",
            Reason = reason,
            CreatedAt = target.UpdatedAt
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Administrator {ActorId} changed administrator access for {TargetId}", actorId, targetId);
        return AdminAccessChangeResult.Success;
    }

    public async Task<AdminAccessChangeResult> SetRoleAsync(Guid actorId, string securityStamp, int accessVersion,
        Guid targetId, string role, string reason, CancellationToken cancellationToken)
    {
        if (role is not ("Administrator" or "SuperAdministrator"))
            throw new ArgumentException("Invalid administrator role.", nameof(role));
        reason = reason.Trim();
        if (reason.Length is < 10 or > 1000)
            throw new ArgumentException("The audit reason must be between 10 and 1000 characters.", nameof(reason));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(90174202431715201)", cancellationToken);
        if (!await IsAuthorizedActorAsync(actorId, securityStamp, accessVersion, cancellationToken))
            return AdminAccessChangeResult.Forbidden;
        if (actorId == targetId)
            return AdminAccessChangeResult.SelfChange;

        var target = await db.Users.SingleOrDefaultAsync(user => user.Id == targetId, cancellationToken);
        var roles = await db.Roles.Where(item => item.NormalizedName == "ADMINISTRATOR" ||
            item.NormalizedName == "SUPERADMINISTRATOR").ToListAsync(cancellationToken);
        var administrator = roles.Single(item => item.NormalizedName == "ADMINISTRATOR");
        var superAdministrator = roles.Single(item => item.NormalizedName == "SUPERADMINISTRATOR");
        var memberships = await db.UserRoles.Where(item => item.UserId == targetId &&
            (item.RoleId == administrator.Id || item.RoleId == superAdministrator.Id)).ToListAsync(cancellationToken);
        if (target is null || memberships.Count == 0)
            return AdminAccessChangeResult.NotFound;

        var desiredRole = role == "Administrator" ? administrator : superAdministrator;
        if (memberships.Count == 1 && memberships[0].RoleId == desiredRole.Id)
            return AdminAccessChangeResult.Success;

        db.UserRoles.RemoveRange(memberships.Where(item => item.RoleId != desiredRole.Id));
        if (!memberships.Any(item => item.RoleId == desiredRole.Id))
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = targetId, RoleId = desiredRole.Id });
        target.AdminAccessVersion = checked(target.AdminAccessVersion + 1);
        target.UpdatedAt = DateTimeOffset.UtcNow;
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = actorId,
            TargetId = targetId,
            Event = role == "Administrator" ? "AdministratorRoleChangedToAdministrator" : "AdministratorRoleChangedToSuperAdministrator",
            Reason = reason,
            CreatedAt = target.UpdatedAt
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Administrator {ActorId} changed administrator role for {TargetId}", actorId, targetId);
        return AdminAccessChangeResult.Success;
    }

    private async Task<bool> IsAuthorizedActorAsync(Guid actorId, string securityStamp, int accessVersion,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == actorId, cancellationToken);
        return actor is not null && actor.Status == "Active" && !actor.AdminAccessDisabled && actor.EmailConfirmed &&
            actor.TwoFactorEnabled && actor.SecurityStamp == securityStamp && actor.AdminAccessVersion == accessVersion &&
            await HasRoleAsync(actorId, "SUPERADMINISTRATOR", cancellationToken);
    }

    private Task<bool> HasRoleAsync(Guid userId, string roleName, CancellationToken cancellationToken) =>
        (from membership in db.UserRoles
         join role in db.Roles on membership.RoleId equals role.Id
         where membership.UserId == userId && role.NormalizedName == roleName
         select membership.UserId).AnyAsync(cancellationToken);
}
