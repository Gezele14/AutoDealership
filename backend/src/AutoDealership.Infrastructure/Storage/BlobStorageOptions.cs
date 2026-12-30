using System.ComponentModel.DataAnnotations;

namespace AutoDealership.Infrastructure.Storage;

public sealed class BlobStorageOptions : IValidatableObject
{
    public const string SectionName = "BlobStorage";

    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    [Required]
    public string ContainerName { get; set; } = "vehicle-images";

    [Required]
    public string PublicBaseUrl { get; set; } = string.Empty;

    public bool AutoCreateContainer { get; set; }

    [Range(1, 50 * 1024 * 1024)]
    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;

    public string[] AllowedContentTypes { get; set; } =
    [
        "image/jpeg",
        "image/png",
        "image/webp"
    ];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ConnectionString.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "BlobStorage:ConnectionString still contains a placeholder value. Configure a real value via .env or user-secrets.",
                [nameof(ConnectionString)]);
        }

        if (!Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out _))
        {
            yield return new ValidationResult(
                "BlobStorage:PublicBaseUrl must be a valid absolute URI.",
                [nameof(PublicBaseUrl)]);
        }
    }
}
