using System.Security.Cryptography;
using System.Text;
using AutoDealership.Api.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace AutoDealership.Api.Security;

public sealed class CsrfTokenService : ICsrfTokenService
{
    private const string ProtectorPurpose = "AutoDealership.Csrf.DoubleSubmit.v1";
    private static readonly TimeSpan DefaultTokenLifetime = TimeSpan.FromHours(12);

    private readonly AuthCookieOptions _cookieOptions;
    private readonly HashSet<string> _allowedOrigins;
    private readonly ITimeLimitedDataProtector _protector;

    public CsrfTokenService(
        IOptions<AuthCookieOptions> cookieOptions,
        IOptions<CorsOptions> corsOptions,
        IDataProtectionProvider dataProtectionProvider)
    {
        _cookieOptions = cookieOptions.Value;
        _allowedOrigins = corsOptions.Value.AllowedOrigins
            .Select(NormalizeOrigin)
            .Where(origin => !string.IsNullOrEmpty(origin))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _protector = dataProtectionProvider
            .CreateProtector(ProtectorPurpose)
            .ToTimeLimitedDataProtector();
    }

    public string IssueToken(HttpContext context)
    {
        var nonce = RandomNumberGenerator.GetBytes(32);
        var protectedBytes = _protector.Protect(nonce, DefaultTokenLifetime);
        var token = Convert.ToBase64String(protectedBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        context.Response.Cookies.Append(
            _cookieOptions.CsrfCookieName,
            token,
            _cookieOptions.BuildCsrfCookieOptions());

        return token;
    }

    public CsrfValidationResult ValidateRequest(HttpContext context)
    {
        if (!IsAllowedOrigin(context.Request))
        {
            return CsrfValidationResult.Failure("Request origin is missing or not allowed.");
        }

        if (!context.Request.Cookies.TryGetValue(_cookieOptions.CsrfCookieName, out var cookieToken) ||
            string.IsNullOrWhiteSpace(cookieToken))
        {
            return CsrfValidationResult.Failure("CSRF cookie is missing.");
        }

        if (!context.Request.Headers.TryGetValue(_cookieOptions.CsrfHeaderName, out var headerValues) ||
            string.IsNullOrWhiteSpace(headerValues.ToString()))
        {
            return CsrfValidationResult.Failure("CSRF header is missing.");
        }

        var headerToken = headerValues.ToString();
        var cookieBytes = Encoding.UTF8.GetBytes(cookieToken);
        var headerBytes = Encoding.UTF8.GetBytes(headerToken);

        if (cookieBytes.Length != headerBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(cookieBytes, headerBytes))
        {
            return CsrfValidationResult.Failure("CSRF token mismatch.");
        }

        if (!IsValidProtectedToken(cookieToken))
        {
            return CsrfValidationResult.Failure("CSRF token signature is invalid or expired.");
        }

        return CsrfValidationResult.Success();
    }

    private bool IsValidProtectedToken(string token)
    {
        try
        {
            var base64 = token.Replace('-', '+').Replace('_', '/');
            var padding = (4 - (base64.Length % 4)) % 4;
            if (padding > 0)
            {
                base64 = base64.PadRight(base64.Length + padding, '=');
            }

            var protectedBytes = Convert.FromBase64String(base64);
            var unprotectedBytes = _protector.Unprotect(protectedBytes);
            return unprotectedBytes.Length == 32;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private bool IsAllowedOrigin(HttpRequest request)
    {
        var originHeader = request.Headers.Origin.ToString();
        if (!string.IsNullOrWhiteSpace(originHeader))
        {
            return _allowedOrigins.Contains(NormalizeOrigin(originHeader));
        }

        var refererHeader = request.Headers.Referer.ToString();
        if (!string.IsNullOrWhiteSpace(refererHeader))
        {
            return _allowedOrigins.Contains(NormalizeOrigin(refererHeader));
        }

        return false;
    }

    private static string NormalizeOrigin(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return string.Empty;
        }

        return $"{uri.Scheme}://{uri.Host}{(uri.IsDefaultPort ? string.Empty : $":{uri.Port}")}";
    }
}
