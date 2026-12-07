using Microsoft.EntityFrameworkCore;

namespace KungFood.Integration.Tests.Messaging;

public class ProbeDbContext(DbContextOptions<ProbeDbContext> options) : DbContext(options)
{
    public const string Schema = "wolverine_check";

    public DbSet<ProbeRow> Probes => Set<ProbeRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ProbeRow>().ToTable("probes", Schema);
}
