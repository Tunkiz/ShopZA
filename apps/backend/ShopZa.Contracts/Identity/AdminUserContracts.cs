using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record AdminUserSummary(
    Guid Id, string FirstName, string LastName, string? Email, string Role, bool TwoFactorEnabled,
    string Status, DateTimeOffset? LastSignIn, bool IsCurrentUser, bool CanChangeAccess);

public sealed record AdminInvitationSummary(Guid Id, string Email, string Role, DateTimeOffset ExpiresAt);

public sealed record AdminUsersPage(
    IReadOnlyList<AdminUserSummary> Users, IReadOnlyList<AdminInvitationSummary> Invitations,
    int Page, bool HasMore, bool CanManage);

public sealed record AdminAccessChangeRequest([Required, StringLength(1000, MinimumLength = 10)] string Reason);

public sealed record AdminRoleChangeRequest(
    [Required, RegularExpression("^(Administrator|SuperAdministrator)$")] string Role,
    [Required, StringLength(1000, MinimumLength = 10)] string Reason);

public sealed record AdminInvitationRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, RegularExpression("^(Administrator|SuperAdministrator)$")] string Role,
    [Required, StringLength(1000, MinimumLength = 10)] string Reason);

public sealed record AdminInvitationEnrollmentRequest(
    [Required, StringLength(128)] string Token,
    [Required, StringLength(100, MinimumLength = 1)] string FirstName,
    [Required, StringLength(100, MinimumLength = 1)] string LastName,
    [Required, StringLength(128, MinimumLength = 12)] string Password);

public sealed record AdminInvitationConfirmationRequest(
    [Required, StringLength(128)] string Token,
    [Required, StringLength(26, MinimumLength = 6)] string Code);
