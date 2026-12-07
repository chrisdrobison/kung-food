using KungFood.DataSources.Postgres.Accounts;
using KungFood.DataSources.Postgres.Eaters;
using KungFood.DataSources.Postgres.Households;
using KungFood.DataSources.Postgres.Invitations;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres;

public class KungFoodDbContext(DbContextOptions<KungFoodDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Passkey> Passkeys => Set<Passkey>();

    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    public DbSet<Household> Households => Set<Household>();

    public DbSet<Member> HouseholdMembers => Set<Member>();

    public DbSet<Eater> Eaters => Set<Eater>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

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
            account
                .HasIndex(a => a.Email)
                .HasDatabaseName(AccountEntityNames.EmailIndex)
                .IsUnique();
            account
                .HasMany(a => a.Passkeys)
                .WithOne()
                .HasForeignKey(p => p.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExternalLogin>(login =>
        {
            login.ToTable("AccountExternalLogins");
            login.HasKey(l => new { l.Provider, l.Subject });
            login.HasIndex(l => l.AccountId);
            login.Property(l => l.Provider).HasMaxLength(50);
            login.Property(l => l.Subject).HasMaxLength(255);
            login
                .HasOne<Account>()
                .WithMany(a => a.ExternalLogins)
                .HasForeignKey(l => l.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Passkey>(passkey =>
        {
            passkey.ToTable("AccountPasskeys");
            passkey.HasKey(p => p.CredentialId);
            passkey.HasIndex(p => p.AccountId);
            passkey.Property(p => p.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<Household>(household =>
        {
            household.ToTable("Households");
            household.HasKey(h => h.Id);
            household.Property(h => h.Name).HasMaxLength(200);
            household
                .HasMany(h => h.Members)
                .WithOne()
                .HasForeignKey(m => m.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Member>(member =>
        {
            member.ToTable("HouseholdMembers");
            member.HasKey(m => new { m.HouseholdId, m.AccountId });
            member.HasIndex(m => m.AccountId);
            member.Property(m => m.Role).HasConversion<string>().HasMaxLength(20);
            member
                .HasOne(m => m.Account)
                .WithMany()
                .HasForeignKey(m => m.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Eater>(eater =>
        {
            eater.ToTable("Eaters");
            eater.HasKey(e => new { e.HouseholdId, e.Id });
            eater.Property(e => e.Name).HasMaxLength(100);
            eater
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(e => e.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Invitation>(invitation =>
        {
            invitation.ToTable("Invitations");
            invitation.HasKey(i => new { i.HouseholdId, i.Id });
            invitation.HasIndex(i => i.TokenHash).IsUnique();
            invitation
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(i => i.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
