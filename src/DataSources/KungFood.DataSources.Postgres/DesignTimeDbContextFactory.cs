using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KungFood.DataSources.Postgres;

/// <summary>Builds the context for <c>dotnet ef</c> without the AppHost.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<KungFoodDbContext>
{
    public KungFoodDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<KungFoodDbContext>()
            .UseNpgsql("Host=localhost;Database=kungfood")
            .Options;

        return new KungFoodDbContext(options);
    }
}
