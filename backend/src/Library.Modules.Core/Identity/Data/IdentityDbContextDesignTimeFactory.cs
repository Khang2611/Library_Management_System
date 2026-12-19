using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Library.Modules.Core.Identity.Data;

public sealed class IdentityDbContextDesignTimeFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        var optionsBuilder = new DbContextOptionsBuilder<IdentityDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Database=library_design;Username=postgres;Password=postgres", npgsql =>
        {
            npgsql.MigrationsAssembly("Library.Modules.Core");
            npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema);
        });
        return new IdentityDbContext(optionsBuilder.Options);
    }
}
