using Microsoft.EntityFrameworkCore;

namespace AutoDealership.Infrastructure.Persistence;

/// <summary>
/// Base EF Core DbContext for Stage 0 foundation.
/// Business entities and Identity tables will be added in Stage 1+.
/// Migrations are never executed automatically at API startup.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }
}
