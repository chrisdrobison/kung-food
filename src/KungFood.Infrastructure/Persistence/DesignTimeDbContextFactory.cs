using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KungFood.Infrastructure.Persistence;

// Lets `dotnet ef` build the context without the AppHost. Migration scaffolding never connects.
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
