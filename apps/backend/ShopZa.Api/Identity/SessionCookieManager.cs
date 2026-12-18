using Microsoft.AspNetCore.Authentication.Cookies;

namespace ShopZa.Api.Identity;

public sealed class SessionCookieManager(bool issuance) : ICookieManager
{
    private static readonly object SuppressRefreshKey = new();
    private readonly ChunkingCookieManager _inner = new();

    public static void SuppressPendingRefresh(HttpContext context) => context.Items[SuppressRefreshKey] = true;

    public string? GetRequestCookie(HttpContext context, string key) =>
        issuance ? null : _inner.GetRequestCookie(context, key);

    public void AppendResponseCookie(HttpContext context, string key, string? value, CookieOptions options)
    {
        // A refresh scheduled for the incoming cookie must not overwrite a newly issued cookie.
        if (!issuance && context.Items.ContainsKey(SuppressRefreshKey))
            return;
        _inner.AppendResponseCookie(context, key, value, options);
    }

    public void DeleteCookie(HttpContext context, string key, CookieOptions options) =>
        _inner.DeleteCookie(context, key, options);
}
