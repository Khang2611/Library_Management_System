using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Library.Modules.Core.Circulation.Data;

/// <summary>Design-time factory để EF Core CLI tạo và kiểm tra migration cho CirculationDbContext.</summary>
public sealed class CirculationDbContextDesignTimeFactory : IDesignTimeDbContextFactory<CirculationDbContext>
{
    public CirculationDbContext CreateDbContext(string[] args)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        var optionsBuilder = new DbContextOptionsBuilder<CirculationDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Database=library_design;Username=postgres;Password=postgres", npgsql =>
        {
            npgsql.MigrationsAssembly("Library.Modules.Core");
            npgsql.MigrationsHistoryTable("__EFMigrationsHistory", CirculationDbContext.Schema);
        });
        return new CirculationDbContext(optionsBuilder.Options);
    }
}

