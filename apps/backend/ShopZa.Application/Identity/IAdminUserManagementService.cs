using ShopZa.Contracts.Identity;

namespace ShopZa.Application.Identity;

public enum AdminAccessChangeResult { Success, Forbidden, NotFound, SelfChange, LastSuperAdministrator }

public interface IAdminUserManagementService
{
    Task<AdminUsersPage> ListAsync(Guid actorId, bool canManage, int page, CancellationToken cancellationToken);
    Task<AdminAccessChangeResult> SetDisabledAsync(Guid actorId, string securityStamp, int accessVersion,
        Guid targetId, bool disabled, string reason, CancellationToken cancellationToken);
    Task<AdminAccessChangeResult> SetRoleAsync(Guid actorId, string securityStamp, int accessVersion,
        Guid targetId, string role, string reason, CancellationToken cancellationToken);
}
