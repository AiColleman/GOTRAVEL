using DMGoTravel.Application.Features.Auth.Dtos;

namespace DMGoTravel.Api.Auth;

internal static class AuthCookies
{
    public const string RefreshCookie = "dmgo_refresh";
    public const string CsrfCookie = "dmgo_csrf";
    public const string CsrfHeader = "X-CSRF-Token";

    public static void Write(HttpContext context, AuthResult result, bool secure)
    {
        // En producción AWS same-origin (CloudFront) configurar AuthCookies:SameSite=Lax; en cross-site HTTPS usa SameSite=None + Secure=true.
        // permite enviar cookies de refresh y CSRF entre dominios distintos.
        // En desarrollo local HTTP, SameSite=Strict evita el rechazo del navegador por SameSite=None sin HTTPS.
        var sameSite = ResolveSameSite(context, secure);

        var refreshOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/",
            Expires = result.RefreshExpiresAtUtc
        };

        var csrfOptions = new CookieOptions
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = sameSite,
            Path = "/",
            Expires = result.RefreshExpiresAtUtc
        };

        context.Response.Cookies.Append(RefreshCookie, result.RefreshToken, refreshOptions);
        context.Response.Cookies.Append(CsrfCookie, result.CsrfToken, csrfOptions);
    }

    public static void Clear(HttpContext context, bool? secureOverride = null)
    {
        var env = context.RequestServices.GetService<IHostEnvironment>();
        var secure = secureOverride ?? (context.Request.IsHttps || (env is not null && !env.IsDevelopment()));
        var sameSite = ResolveSameSite(context, secure);

        context.Response.Cookies.Delete(RefreshCookie, new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite
        });

        context.Response.Cookies.Delete(CsrfCookie, new CookieOptions
        {
            Path = "/",
            HttpOnly = false,
            Secure = secure,
            SameSite = sameSite
        });
    }

    private static SameSiteMode ResolveSameSite(HttpContext context, bool secure)
    {
        var config = context.RequestServices.GetService<IConfiguration>();
        var configured = config?["AuthCookies:SameSite"];
        if (!string.IsNullOrWhiteSpace(configured) &&
            Enum.TryParse<SameSiteMode>(configured, ignoreCase: true, out var parsed))
        {
            return parsed == SameSiteMode.None && !secure ? SameSiteMode.Lax : parsed;
        }

        return secure ? SameSiteMode.None : SameSiteMode.Strict;
    }

    public static bool HasValidCsrf(HttpContext context)
    {
        var header = context.Request.Headers[CsrfHeader].ToString();
        var cookie = context.Request.Cookies[CsrfCookie];
        return !string.IsNullOrWhiteSpace(header) &&
               !string.IsNullOrWhiteSpace(cookie) &&
               string.Equals(header, cookie, StringComparison.Ordinal);
    }
}
