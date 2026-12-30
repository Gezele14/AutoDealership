using System.Net;
using System.Text.Json;
using AutoDealership.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AutoDealership.IntegrationTests.Health;

public sealed class HealthAndSecurityTests
{
    [Fact]
    public async Task HealthLive_ReturnsOkHealthy()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("Healthy", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task HealthReady_ReturnsOk_WhenDependenciesAreHealthy()
    {
        using var factory = new CustomWebApplicationFactory
        {
            SimulatedSqlStatus = HealthStatus.Healthy,
            SimulatedBlobStatus = HealthStatus.Healthy
        };
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("Healthy", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task HealthReady_ReturnsServiceUnavailable_WhenSqlServerIsUnhealthy()
    {
        using var factory = new CustomWebApplicationFactory
        {
            SimulatedSqlStatus = HealthStatus.Unhealthy,
            SimulatedBlobStatus = HealthStatus.Healthy
        };
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Cors_AllowsConfiguredOriginWithCredentials_AndRejectsUnknownOrigin()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        allowedRequest.Headers.Add("Origin", "http://localhost:5173");
        var allowedResponse = await client.SendAsync(allowedRequest);

        Assert.Equal("http://localhost:5173", allowedResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", allowedResponse.Headers.GetValues("Access-Control-Allow-Credentials").Single());

        using var blockedRequest = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        blockedRequest.Headers.Add("Origin", "http://evil.example");
        var blockedResponse = await client.SendAsync(blockedRequest);

        Assert.False(blockedResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task CsrfEndpoint_IssuesCookieAndToken_AndMiddlewareBlocksInvalidDoubleSubmit()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Issue CSRF token
        var csrfResponse = await client.GetAsync("/api/security/csrf");
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);

        var setCookie = csrfResponse.Headers.GetValues("Set-Cookie").FirstOrDefault(c => c.StartsWith("XSRF-TOKEN="));
        Assert.NotNull(setCookie);
        Assert.DoesNotContain("httponly", setCookie, StringComparison.OrdinalIgnoreCase);

        // 2. Protected POST without CSRF header / invalid origin must return 403 Forbidden
        using var invalidPost = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        invalidPost.Headers.Add("Origin", "http://evil.example");
        var blocked = await client.SendAsync(invalidPost);

        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("application/problem+json", blocked.Content.Headers.ContentType?.MediaType);

        // 3. Protected POST with valid Origin + matching double-submit token passes CSRF middleware
        //    (returns 404 because /api/auth/refresh commercial endpoint is implemented in Stage 2)
        var json = await csrfResponse.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var token = doc.RootElement.GetProperty("token").GetString()!;

        using var validPost = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        validPost.Headers.Add("Origin", "http://localhost:5173");
        validPost.Headers.Add("Cookie", $"XSRF-TOKEN={token}");
        validPost.Headers.Add("X-XSRF-TOKEN", token);
        var passedCsrf = await client.SendAsync(validPost);

        Assert.Equal(HttpStatusCode.NotFound, passedCsrf.StatusCode);
    }

    [Fact]
    public async Task CsrfMiddleware_RejectsForgedToken_EvenWhenCookieAndHeaderMatch()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        using var forgedPost = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        forgedPost.Headers.Add("Origin", "http://localhost:5173");
        forgedPost.Headers.Add("Cookie", "XSRF-TOKEN=attacker-injected-value");
        forgedPost.Headers.Add("X-XSRF-TOKEN", "attacker-injected-value");

        var response = await client.SendAsync(forgedPost);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
