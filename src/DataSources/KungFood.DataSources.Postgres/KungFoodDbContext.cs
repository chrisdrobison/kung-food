using KungFood.DataSources.Postgres.Accounts;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres;

public class KungFoodDbContext(DbContextOptions<KungFoodDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Passkey> Passkeys => Set<Passkey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresExtension("pg_trgm")
            .HasPostgresExtension("unaccent")
            .HasPostgresExtension("citext")
            .HasPostgresExtension("vector");

        modelBuilder.Entity<Account>(account =>
        {
            account.ToTable("Accounts");
            account.HasKey(a => a.Id);
            account.Property(a => a.Email).HasColumnType("citext").HasMaxLength(254);
            account.Property(a => a.DisplayName).HasMaxLength(100);
            account.HasIndex(a => a.Email).HasDatabaseName(AccountEntityNames.EmailIndex).IsUnique();
            account.HasMany(a => a.Passkeys).WithOne().HasForeignKey(p => p.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Passkey>(passkey =>
        {
            passkey.ToTable("AccountPasskeys");
            passkey.HasKey(p => p.CredentialId);
            passkey.HasIndex(p => p.AccountId);
            passkey.Property(p => p.Name).HasMaxLength(200);
        });
    }
}
