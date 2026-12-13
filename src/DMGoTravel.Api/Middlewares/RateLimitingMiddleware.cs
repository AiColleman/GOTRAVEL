using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DMGoTravel.Application.Common.Interfaces;

namespace DMGoTravel.Api.Middlewares;

/// <summary>
/// Middleware de Rate Limiting distribuido (Spec 016) con respuesta RFC 7807 (429 Too Many Requests + Retry-After).
/// </summary>
public sealed class RateLimitingMiddleware
{
    private static readonly JsonSerializerOptions ProblemJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly RequestDelegate _next;
    private readonly IDistributedRateLimiter _limiter;

    public RateLimitingMiddleware(RequestDelegate next, IDistributedRateLimiter limiter)
    {
        _next = next;
        _limiter = limiter;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var policy = ResolvePolicy(context.Request);
        if (policy is null)
        {
            await _next(context);
            return;
        }

        var subject = ResolveSubject(context, policy);
        var decision = await _limiter.EvaluateAsync(policy, subject, context.RequestAborted);

        context.Response.Headers["X-RateLimit-Limit"] = decision.Limit.ToString(CultureInfo.InvariantCulture);
        context.Response.Headers["X-RateLimit-Remaining"] = decision.Remaining.ToString(CultureInfo.InvariantCulture);

        if (!decision.IsAllowed)
        {
            var retryAfter = Math.Max(1, decision.RetryAfterSeconds).ToString(CultureInfo.InvariantCulture);
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.ContentType = "application/problem+json";
            context.Response.Headers["Retry-After"] = retryAfter;

            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            var problem = new
            {
                type = "https://dmgotravel.com/errors/rate_limit_exceeded",
                title = "Demasiadas solicitudes",
                status = StatusCodes.Status429TooManyRequests,
                code = "rate_limit_exceeded",
                traceId,
                detail = $"Se superó el límite de solicitudes permitidas ({decision.Limit} por ventana). Intente nuevamente en {retryAfter} segundos.",
                instance = context.Request.Path.Value
            };

            await context.Response.WriteAsync(
                JsonSerializer.Serialize(problem, ProblemJsonOptions),
                context.RequestAborted);
            return;
        }

        await _next(context);
    }

    private static string? ResolvePolicy(HttpRequest request)
    {
        if (!HttpMethods.IsPost(request.Method))
        {
            return null;
        }

        var path = (request.Path.Value ?? string.Empty).TrimEnd('/');
        if (string.Equals(path, "/api/v1/auth/login", StringComparison.OrdinalIgnoreCase))
        {
            return "auth.login";
        }

        if (string.Equals(path, "/api/v1/auth/register", StringComparison.OrdinalIgnoreCase))
        {
            return "auth.register";
        }

        if (string.Equals(path, "/api/v1/auth/password/forgot", StringComparison.OrdinalIgnoreCase))
        {
            return "auth.forgot_password";
        }

        if (string.Equals(path, "/api/v1/reservations", StringComparison.OrdinalIgnoreCase))
        {
            return "reservations.create";
        }

        return null;
    }

    private static string ResolveSubject(HttpContext context, string policy)
    {
        if (policy == "reservations.create")
        {
            var sub = context.User?.FindFirst("sub")?.Value;
            if (!string.IsNullOrWhiteSpace(sub))
            {
                return $"uid:{sub}";
            }
        }

        var ip = context.Connection.RemoteIpAddress?.ToString();
        return string.IsNullOrWhiteSpace(ip) ? "ip:local" : $"ip:{ip}";
    }
}
