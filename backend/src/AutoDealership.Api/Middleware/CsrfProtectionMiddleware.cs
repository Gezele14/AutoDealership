using AutoDealership.Api.Configuration;
using AutoDealership.Api.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AutoDealership.Api.Middleware;

public sealed class CsrfProtectionMiddleware
{
    private static readonly HashSet<string> UnsafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    private static readonly string[] CookieAuthenticatedPrefixes =
    [
        "/api/auth/refresh",
        "/api/auth/logout",
        "/api/security/csrf/verify"
    ];

    private readonly RequestDelegate _next;

    public CsrfProtectionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ICsrfTokenService csrfTokenService,
        IOptions<AuthCookieOptions> cookieOptions)
    {
        if (RequiresCsrfValidation(context.Request, cookieOptions.Value))
        {
            var result = csrfTokenService.ValidateRequest(context);
            if (!result.IsValid)
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "CSRF validation failed.",
                    Detail = result.FailureReason,
                    Instance = context.Request.Path
                };

                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(
                    problem,
                    options: null,
                    contentType: "application/problem+json");
                return;
            }
        }

        await _next(context);
    }

    private static bool RequiresCsrfValidation(HttpRequest request, AuthCookieOptions options)
    {
        if (!UnsafeMethods.Contains(request.Method))
        {
            return false;
        }

        if (request.Cookies.ContainsKey(options.RefreshTokenCookieName))
        {
            return true;
        }

        return CookieAuthenticatedPrefixes.Any(prefix =>
            request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));
    }
}
