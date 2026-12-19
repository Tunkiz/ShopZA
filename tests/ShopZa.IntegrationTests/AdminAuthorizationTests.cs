using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Api.Identity;

namespace ShopZa.IntegrationTests;

public sealed class AdminAuthorizationTests
{
    [Theory]
    [InlineData("Administrator", true, true, false)]
    [InlineData("SuperAdministrator", true, true, true)]
    [InlineData("Customer", true, false, false)]
    [InlineData("Vendor", true, false, false)]
    [InlineData("Administrator", false, false, false)]
    [InlineData("SuperAdministrator", false, false, false)]
    public async Task AdminPoliciesRequireTheAppropriateRoleAndMfa(
        string role, bool mfa, bool adminAllowed, bool superAdminAllowed)
    {
        using var factory = new ShopZaApiFactory();
        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();
        var claims = new List<Claim> { new(ClaimTypes.Role, role) };
        if (mfa) claims.Add(new Claim(AdminAuthorizationPolicies.AuthenticationMethodsClaim, AdminAuthorizationPolicies.MultiFactorMethod));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));

        Assert.Equal(adminAllowed, (await authorization.AuthorizeAsync(user, null, AdminAuthorizationPolicies.AdminAccess)).Succeeded);
        Assert.Equal(superAdminAllowed, (await authorization.AuthorizeAsync(user, null, AdminAuthorizationPolicies.SuperAdminAccess)).Succeeded);
    }

    [Fact]
    public async Task UnauthenticatedClaimsNeverAuthorizeAdminAccess()
    {
        using var factory = new ShopZaApiFactory();
        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Role, "SuperAdministrator"),
            new Claim(AdminAuthorizationPolicies.AuthenticationMethodsClaim, AdminAuthorizationPolicies.MultiFactorMethod)
        ]));

        Assert.False((await authorization.AuthorizeAsync(user, null, AdminAuthorizationPolicies.AdminAccess)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(user, null, AdminAuthorizationPolicies.SuperAdminAccess)).Succeeded);
    }

    [Fact]
    public async Task ClaimsFromSeparateIdentitiesCannotCombineToAuthorize()
    {
        using var factory = new ShopZaApiFactory();
        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();
        var user = new ClaimsPrincipal(
        [
            new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdministrator")], "test"),
            new ClaimsIdentity([new Claim(AdminAuthorizationPolicies.AuthenticationMethodsClaim,
                AdminAuthorizationPolicies.MultiFactorMethod)])
        ]);

        Assert.False((await authorization.AuthorizeAsync(user, null, AdminAuthorizationPolicies.AdminAccess)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(user, null, AdminAuthorizationPolicies.SuperAdminAccess)).Succeeded);
    }
}
