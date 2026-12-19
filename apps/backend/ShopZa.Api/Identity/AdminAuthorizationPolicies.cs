using System.Security.Claims;

namespace ShopZa.Api.Identity;

public static class AdminAuthorizationPolicies
{
    public const string AdminAccess = "AdminAccess";
    public const string SuperAdminAccess = "SuperAdminAccess";
    public const string AuthenticationMethodsClaim = "amr";
    public const string MultiFactorMethod = "mfa";

    public static bool HasMfaRole(ClaimsPrincipal user, params string[] roles) =>
        user.Identities.Any(identity => identity.IsAuthenticated &&
            identity.HasClaim(AuthenticationMethodsClaim, MultiFactorMethod) &&
            roles.Any(role => identity.HasClaim(identity.RoleClaimType, role)));
}
