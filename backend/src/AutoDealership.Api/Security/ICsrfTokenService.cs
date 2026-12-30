namespace AutoDealership.Api.Security;

public sealed record CsrfValidationResult(bool IsValid, string? FailureReason = null)
{
    public static CsrfValidationResult Success() => new(true);
    public static CsrfValidationResult Failure(string reason) => new(false, reason);
}

public interface ICsrfTokenService
{
    string IssueToken(HttpContext context);
    CsrfValidationResult ValidateRequest(HttpContext context);
}
