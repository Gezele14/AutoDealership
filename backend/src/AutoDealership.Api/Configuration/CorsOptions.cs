using System.ComponentModel.DataAnnotations;

namespace AutoDealership.Api.Configuration;

public sealed class CorsOptions : IValidatableObject
{
    public const string SectionName = "Cors";

    [Required]
    [MinLength(1)]
    public string[] AllowedOrigins { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var origin in AllowedOrigins)
        {
            if (string.IsNullOrWhiteSpace(origin) || origin.Trim() == "*")
            {
                yield return new ValidationResult(
                    "Cors:AllowedOrigins cannot contain empty values or wildcard '*'. Explicit origins are required when AllowCredentials is enabled.",
                    [nameof(AllowedOrigins)]);
                continue;
            }

            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                yield return new ValidationResult(
                    $"Cors:AllowedOrigins contains an invalid origin: '{origin}'.",
                    [nameof(AllowedOrigins)]);
            }
        }
    }
}
