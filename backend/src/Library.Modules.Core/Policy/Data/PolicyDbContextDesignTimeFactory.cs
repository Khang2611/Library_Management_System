using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Library.Modules.Core.Policy.Data;

public sealed class PolicyDbContextDesignTimeFactory : IDesignTimeDbContextFactory<PolicyDbContext>
{
    public PolicyDbContext CreateDbContext(string[] args)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        var optionsBuilder = new DbContextOptionsBuilder<PolicyDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Database=library_design;Username=postgres;Password=postgres", npgsql =>
        {
            npgsql.MigrationsAssembly("Library.Modules.Core");
            npgsql.MigrationsHistoryTable("__EFMigrationsHistory", PolicyDbContext.Schema);
        });
        return new PolicyDbContext(optionsBuilder.Options);
    }
}

