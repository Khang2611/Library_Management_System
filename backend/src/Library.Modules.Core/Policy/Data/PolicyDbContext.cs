using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Policy.Data;

public class PolicyDbContext(DbContextOptions<PolicyDbContext> options) : DbContext(options)
{
    public const string Schema = "policy";

    public DbSet<PolicyVersion> PolicyVersions => Set<PolicyVersion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(PolicyDbContext).Assembly,
            t => t.Namespace?.StartsWith("Library.Modules.Core.Policy") == true);
    }
}

