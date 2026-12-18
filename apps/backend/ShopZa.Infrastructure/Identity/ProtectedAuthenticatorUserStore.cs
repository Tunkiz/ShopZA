using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class ProtectedAuthenticatorUserStore(
    ShopZaDbContext context,
    IdentityErrorDescriber describer,
    IDataProtectionProvider protection)
    : UserStore<ShopZaUser, IdentityRole<Guid>, ShopZaDbContext, Guid>(context, describer)
{
    private readonly IDataProtector _protector = protection.CreateProtector("ShopZa.AuthenticatorKey.v1");

    public override Task SetAuthenticatorKeyAsync(ShopZaUser user, string key, CancellationToken cancellationToken = default) =>
        base.SetAuthenticatorKeyAsync(user, _protector.Protect(key), cancellationToken);

    public override async Task<string?> GetAuthenticatorKeyAsync(ShopZaUser user, CancellationToken cancellationToken = default)
    {
        var key = await base.GetAuthenticatorKeyAsync(user, cancellationToken);
        return key is null ? null : _protector.Unprotect(key);
    }
}
