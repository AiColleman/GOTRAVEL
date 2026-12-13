using DMGoTravel.Api.Auth;
using DMGoTravel.Api.Contracts;
using DMGoTravel.Application.Common.Exceptions;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Application.Features.Auth.ForgotPassword;
using DMGoTravel.Application.Features.Auth.Google;
using DMGoTravel.Application.Features.Auth.Login;
using DMGoTravel.Application.Features.Auth.Logout;
using DMGoTravel.Application.Features.Auth.Refresh;
using DMGoTravel.Application.Features.Auth.Register;
using DMGoTravel.Application.Features.Auth.ResendVerification;
using DMGoTravel.Application.Features.Auth.ResetPassword;
using DMGoTravel.Application.Features.Auth.VerifyEmail;
using MediatR;

namespace DMGoTravel.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/register", async (
            RegisterRequest request,
            IMediator mediator,
            HttpContext context,
            IWebHostEnvironment environment,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(
                new RegisterCommand(request.Email, request.Password, request.FullName, request.Phone),
                cancellationToken);

            AuthCookies.Write(context, result, secure: !environment.IsDevelopment());
            return Results.Created("/api/v1/profile", result.Session);
        })
        .AllowAnonymous();

        group.MapPost("/login", async (
            LoginRequest request,
            IMediator mediator,
            HttpContext context,
            IWebHostEnvironment environment,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(
                new LoginCommand(request.Email, request.Password),
                cancellationToken);

            AuthCookies.Write(context, result, secure: !environment.IsDevelopment());
            return Results.Ok(result.Session);
        })
        .AllowAnonymous();

        group.MapPost("/refresh", async (
            IMediator mediator,
            HttpContext context,
            IWebHostEnvironment environment,
            CancellationToken cancellationToken) =>
        {
            if (!AuthCookies.HasValidCsrf(context))
            {
                throw new UnauthorizedAppException("Falta la prueba CSRF o no coincide.");
            }

            var rawRefresh = context.Request.Cookies[AuthCookies.RefreshCookie];
            if (string.IsNullOrWhiteSpace(rawRefresh))
            {
                throw new UnauthorizedAppException();
            }

            var result = await mediator.Send(new RefreshCommand(rawRefresh), cancellationToken);
            AuthCookies.Write(context, result, secure: !environment.IsDevelopment());
            return Results.Ok(result.Session);
        })
        .AllowAnonymous();

        group.MapPost("/logout", async (
            IMediator mediator,
            HttpContext context,
            CancellationToken cancellationToken) =>
        {
            if (AuthCookies.HasValidCsrf(context))
            {
                var rawRefresh = context.Request.Cookies[AuthCookies.RefreshCookie];
                await mediator.Send(new LogoutCommand(rawRefresh), cancellationToken);
            }

            AuthCookies.Clear(context);
            return Results.NoContent();
        })
        .RequireAuthorization();

        group.MapPost("/verify-email", async (
            VerifyEmailRequest request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(new VerifyEmailCommand(request.Token), cancellationToken);
            return Results.Ok(result);
        })
        .AllowAnonymous();

        group.MapPost("/verify-email/resend", async (
            HttpContext httpContext,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(
                new ResendVerificationCommand(IdempotencyHeader.Read(httpContext)),
                cancellationToken);

            return Results.Accepted(value: result);
        })
        .RequireAuthorization();

        group.MapPost("/password/forgot", async (
            ForgotPasswordRequest request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(new ForgotPasswordCommand(request.Email), cancellationToken);
            return Results.Accepted(value: result);
        })
        .AllowAnonymous();

        group.MapPost("/password/reset", async (
            ResetPasswordRequest request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(
                new ResetPasswordCommand(request.Token, request.NewPassword),
                cancellationToken);

            return Results.Ok(result);
        })
        .AllowAnonymous();

        group.MapGet("/google/start", (
            string? returnUrl,
            IGoogleOAuthService googleOAuth,
            HttpContext context) =>
        {
            if (!googleOAuth.IsConfigured)
            {
                var accept = context.Request.Headers.Accept.ToString();
                if (accept.Contains("text/html", StringComparison.OrdinalIgnoreCase))
                {
                    var redirectToSpa =
                        $"{googleOAuth.FrontendBaseUrl}/acceso?oauthError=google_oauth_not_configured";
                    return Results.Redirect(redirectToSpa, permanent: false);
                }
            }

            var start = googleOAuth.CreateAuthorizationStart(returnUrl);
            return Results.Redirect(start.AuthorizationUrl, permanent: false);
        })
        .AllowAnonymous();

        group.MapGet("/google/callback", async (
            string? code,
            string? state,
            string? error,
            IMediator mediator,
            IGoogleOAuthService googleOAuth,
            HttpContext context,
            IWebHostEnvironment environment,
            CancellationToken cancellationToken) =>
        {
            var wantsHtmlRedirect = context.Request.Headers.Accept
                .ToString()
                .Contains("text/html", StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(error))
            {
                if (wantsHtmlRedirect)
                {
                    return Results.Redirect(
                        $"{googleOAuth.FrontendBaseUrl}/acceso?oauthError={Uri.EscapeDataString(error)}",
                        permanent: false);
                }

                throw new UnauthorizedAppException($"Google OAuth cancelado o rechazado: {error}");
            }

            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
            {
                throw new UnauthorizedAppException("Faltan los parámetros 'code' o 'state' del callback de Google.");
            }

            // Cuando el navegador llega por redirección HTML directa a un dominio de API distinto del dominio SPA
            // (cuando API y SPA operan en orígenes distintos), delegar code/state a la SPA para que el intercambio final ocurra
            // en mismo origen y las cookies dmgo_refresh / dmgo_csrf queden first-party sobre el dominio público.
            if (wantsHtmlRedirect &&
                Uri.TryCreate(googleOAuth.FrontendBaseUrl, UriKind.Absolute, out var frontendUri) &&
                !string.Equals(context.Request.Host.Host, frontendUri.Host, StringComparison.OrdinalIgnoreCase))
            {
                var spaCallbackUrl =
                    $"{googleOAuth.FrontendBaseUrl.TrimEnd('/')}/acceso?code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(state)}";
                return Results.Redirect(spaCallbackUrl, permanent: false);
            }

            var result = await mediator.Send(
                new GoogleCallbackCommand(code, state),
                cancellationToken);

            AuthCookies.Write(context, result.Auth, secure: !environment.IsDevelopment());

            if (wantsHtmlRedirect)
            {
                var targetPath = string.IsNullOrWhiteSpace(result.ReturnUrl)
                    ? "/cuenta"
                    : result.ReturnUrl;
                return Results.Redirect(
                    $"{googleOAuth.FrontendBaseUrl}/acceso?oauthSuccess=1&returnTo={Uri.EscapeDataString(targetPath)}",
                    permanent: false);
            }

            return Results.Ok(result.Auth.Session);
        })
        .AllowAnonymous();

        group.MapPost("/google/link", async (
            GoogleLinkRequest request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(
                new GoogleLinkCommand(request.Code, request.State),
                cancellationToken);

            return Results.Ok(result);
        })
        .RequireAuthorization();

        return app;
    }
}
