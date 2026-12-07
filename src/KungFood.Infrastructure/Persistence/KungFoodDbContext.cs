using Microsoft.EntityFrameworkCore;

namespace KungFood.Infrastructure.Persistence;

public class KungFoodDbContext(DbContextOptions<KungFoodDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresExtension("pg_trgm")
            .HasPostgresExtension("unaccent")
            .HasPostgresExtension("citext")
            .HasPostgresExtension("vector");
    }
}
