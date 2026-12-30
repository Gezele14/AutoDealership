using System.ComponentModel.DataAnnotations;

namespace AutoDealership.Api.Configuration;

public sealed class AuthCookieOptions : IValidatableObject
{
    public const string SectionName = "AuthCookies";

    public bool Secure { get; set; } = true;

    public SameSiteMode SameSite { get; set; } = SameSiteMode.Strict;

    [Required]
    public string RefreshTokenCookieName { get; set; } = "autodealership_refresh";

    [Required]
    public string RefreshTokenPath { get; set; } = "/api/auth";

    [Required]
    public string CsrfCookieName { get; set; } = "XSRF-TOKEN";

    [Required]
    public string CsrfHeaderName { get; set; } = "X-XSRF-TOKEN";

    public CookieOptions BuildRefreshTokenCookieOptions(DateTimeOffset expiresUtc) => new()
    {
        HttpOnly = true,
        Secure = Secure,
        SameSite = SameSite,
        Path = RefreshTokenPath,
        Expires = expiresUtc,
        IsEssential = true
    };

    public CookieOptions BuildCsrfCookieOptions() => new()
    {
        HttpOnly = false,
        Secure = Secure,
        SameSite = SameSite,
        Path = "/",
        IsEssential = true
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SameSite == SameSiteMode.None && !Secure)
        {
            yield return new ValidationResult(
                "AuthCookies:Secure must be true when SameSite is None.",
                [nameof(Secure), nameof(SameSite)]);
        }
    }
}
