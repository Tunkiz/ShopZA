using System.Security.Claims;

namespace ShopZa.Api.Identity;

public static class CustomerClaims
{
    public static void RestrictRoles(ClaimsPrincipal principal)
    {
        foreach (var identity in principal.Identities)
        {
            foreach (var claim in identity.FindAll(identity.RoleClaimType)
                .Where(claim => claim.Value != "Customer").ToArray())
                identity.RemoveClaim(claim);
        }
    }
}
