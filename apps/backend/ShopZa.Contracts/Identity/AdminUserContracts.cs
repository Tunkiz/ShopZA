using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record AdminUserSummary(
    Guid Id, string FirstName, string LastName, string? Email, string Role, bool TwoFactorEnabled,
    string Status, DateTimeOffset? LastSignIn, bool IsCurrentUser, bool CanChangeAccess);

public sealed record AdminUsersPage(IReadOnlyList<AdminUserSummary> Users, int Page, bool HasMore, bool CanManage);

public sealed record AdminAccessChangeRequest([Required, StringLength(1000, MinimumLength = 10)] string Reason);

public sealed record AdminRoleChangeRequest(
    [Required, RegularExpression("^(Administrator|SuperAdministrator)$")] string Role,
    [Required, StringLength(1000, MinimumLength = 10)] string Reason);
