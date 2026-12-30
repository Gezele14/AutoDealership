using System.ComponentModel.DataAnnotations;

namespace AutoDealership.Infrastructure.Persistence;

public sealed class DatabaseOptions : IValidatableObject
{
    public const string SectionName = "ConnectionStrings";

    [Required]
    public string DefaultConnection { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DefaultConnection.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "ConnectionStrings:DefaultConnection still contains a placeholder value. Configure a real connection string via .env or dotnet user-secrets.",
                [nameof(DefaultConnection)]);
        }
    }
}
