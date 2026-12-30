using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AutoDealership.IntegrationTests.Infrastructure;

/// <summary>
/// Stage 0 test factory using controlled doubles for SQL Server and Blob Storage health checks
/// so integration tests run without requiring an external SQL Server instance or personal credentials.
/// Real integration tests against SQL Server and Azurite will be added in subsequent stages.
/// </summary>
public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public HealthStatus SimulatedSqlStatus { get; set; } = HealthStatus.Healthy;
    public HealthStatus SimulatedBlobStatus { get; set; } = HealthStatus.Healthy;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            var testSettings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=localhost,1433;Database=AutoDealershipTestDb;User Id=testuser;Password=TestOnlyPassword123!;TrustServerCertificate=True;",
                ["BlobStorage:ConnectionString"] =
                    "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://localhost:10000/devstoreaccount1;",
                ["BlobStorage:ContainerName"] = "vehicle-images",
                ["BlobStorage:PublicBaseUrl"] = "http://localhost:10000/devstoreaccount1",
                ["Cors:AllowedOrigins:0"] = "http://localhost:5173",
                ["AuthCookies:Secure"] = "false",
                ["AuthCookies:SameSite"] = "Lax"
            };

            configBuilder.AddInMemoryCollection(testSettings);
        });

        builder.ConfigureServices(services =>
        {
            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                options.Registrations.Clear();

                options.Registrations.Add(new HealthCheckRegistration(
                    "sqlserver",
                    _ => new DelegatingHealthCheck(() => SimulatedSqlStatus, "Simulated SQL Server check"),
                    failureStatus: HealthStatus.Unhealthy,
                    tags: ["ready"]));

                options.Registrations.Add(new HealthCheckRegistration(
                    "blobstorage",
                    _ => new DelegatingHealthCheck(() => SimulatedBlobStatus, "Simulated Blob Storage check"),
                    failureStatus: HealthStatus.Unhealthy,
                    tags: ["ready"]));
            });
        });
    }

    private sealed class DelegatingHealthCheck(Func<HealthStatus> statusProvider, string description) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            var status = statusProvider();
            return Task.FromResult(new HealthCheckResult(status, description));
        }
    }
}
