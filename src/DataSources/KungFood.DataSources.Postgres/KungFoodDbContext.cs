using KungFood.DataSources.Postgres.AccessTokens;
using KungFood.DataSources.Postgres.Accounts;
using KungFood.DataSources.Postgres.Admin;
using KungFood.DataSources.Postgres.ArchiveRestores;
using KungFood.DataSources.Postgres.Calendar;
using KungFood.DataSources.Postgres.CookbookActivity;
using KungFood.DataSources.Postgres.Cookbooks;
using KungFood.DataSources.Postgres.CookbookSharing;
using KungFood.DataSources.Postgres.CookLog;
using KungFood.DataSources.Postgres.DataProtection;
using KungFood.DataSources.Postgres.Eaters;
using KungFood.DataSources.Postgres.Foods;
using KungFood.DataSources.Postgres.Households;
using KungFood.DataSources.Postgres.Imports;
using KungFood.DataSources.Postgres.Invitations;
using KungFood.DataSources.Postgres.Menus;
using KungFood.DataSources.Postgres.Models;
using KungFood.DataSources.Postgres.OAuth;
using KungFood.DataSources.Postgres.Pantry;
using KungFood.DataSources.Postgres.Planning;
using KungFood.DataSources.Postgres.PublicCookbooks;
using KungFood.DataSources.Postgres.PublicRecipes;
using KungFood.DataSources.Postgres.RecipeComments;
using KungFood.DataSources.Postgres.RecipePhotos;
using KungFood.DataSources.Postgres.Recipes;
using KungFood.DataSources.Postgres.RecipeViews;
using KungFood.DataSources.Postgres.Shopping;
using KungFood.DataSources.Postgres.Storage;
using KungFood.Domain.OAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KungFood.DataSources.Postgres;

public class KungFoodDbContext(DbContextOptions<KungFoodDbContext> options) : DbContext(options)
{
    internal Guid? CurrentHouseholdId { get; set; }

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<AccountPassword> AccountPasswords => Set<AccountPassword>();

    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();

    public DbSet<InstanceAdmin> InstanceAdmins => Set<InstanceAdmin>();

    public DbSet<AdminAction> AdminActions => Set<AdminAction>();

    public DbSet<ServerSettings> ServerSettings => Set<ServerSettings>();

    public DbSet<SignUpInvite> SignUpInvites => Set<SignUpInvite>();

    public DbSet<Passkey> Passkeys => Set<Passkey>();

    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    public DbSet<Household> Households => Set<Household>();

    public DbSet<Member> HouseholdMembers => Set<Member>();

    public DbSet<HouseholdDeletionNotice> HouseholdDeletionNotices =>
        Set<HouseholdDeletionNotice>();

    public DbSet<Eater> Eaters => Set<Eater>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<Import> Imports => Set<Import>();

    public DbSet<ModelCall> ModelCalls => Set<ModelCall>();

    public DbSet<HouseholdModelKey> HouseholdModelKeys => Set<HouseholdModelKey>();

    public DbSet<StoredBlob> StoredBlobs => Set<StoredBlob>();

    public DbSet<StorageCheck> StorageChecks => Set<StorageCheck>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<RecipeVersion> RecipeVersions => Set<RecipeVersion>();

    public DbSet<RecipePhoto> RecipePhotos => Set<RecipePhoto>();

    public DbSet<Cookbook> Cookbooks => Set<Cookbook>();

    public DbSet<ArchiveRestore> ArchiveRestores => Set<ArchiveRestore>();

    public DbSet<CookbookShare> CookbookShares => Set<CookbookShare>();

    public DbSet<PublicCookbookLink> PublicCookbookLinks => Set<PublicCookbookLink>();

    public DbSet<PublicRecipeLink> PublicRecipeLinks => Set<PublicRecipeLink>();

    public DbSet<RecipeComment> RecipeComments => Set<RecipeComment>();

    public DbSet<CookbookActivityRead> CookbookActivityReads => Set<CookbookActivityRead>();

    public DbSet<RecipeView> RecipeViews => Set<RecipeView>();

    public DbSet<CookbookRecipe> CookbookRecipes => Set<CookbookRecipe>();

    public DbSet<CookbookSection> CookbookSections => Set<CookbookSection>();

    public DbSet<DifferentRecipePair> DifferentRecipes => Set<DifferentRecipePair>();

    public DbSet<CookLogEntry> CookLogEntries => Set<CookLogEntry>();

    public DbSet<CookLogVerdict> CookLogVerdicts => Set<CookLogVerdict>();

    public DbSet<ShoppingList> ShoppingLists => Set<ShoppingList>();

    public DbSet<ShoppingItem> ShoppingItems => Set<ShoppingItem>();

    public DbSet<ShoppingContribution> ShoppingContributions => Set<ShoppingContribution>();

    public DbSet<HouseholdPantry> Pantries => Set<HouseholdPantry>();

    public DbSet<PantryLocation> PantryLocations => Set<PantryLocation>();

    public DbSet<PantryStock> PantryStocks => Set<PantryStock>();

    public DbSet<PantryBarcode> PantryBarcodes => Set<PantryBarcode>();

    public DbSet<HouseholdFoodWeight> HouseholdFoodWeights => Set<HouseholdFoodWeight>();

    public DbSet<WeekPlan> WeekPlans => Set<WeekPlan>();

    public DbSet<PlannedMeal> PlannedMeals => Set<PlannedMeal>();

    public DbSet<Menu> Menus => Set<Menu>();

    public DbSet<MenuDish> MenuDishes => Set<MenuDish>();

    public DbSet<CalendarFeed> CalendarFeeds => Set<CalendarFeed>();

    public DbSet<OAuthSigningKey> OAuthSigningKeys => Set<OAuthSigningKey>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<AccessToken> AccessTokens => Set<AccessToken>();

    public DbSet<Foods.Food> Foods => Set<Foods.Food>();

    public DbSet<FoodPortion> FoodPortions => Set<FoodPortion>();

    public DbSet<FoodSeedState> FoodSeedStates => Set<FoodSeedState>();

    /// <summary>
    /// Turns off EF's scalar collection warning, which mistakes the <c>tsvector</c> columns for arrays.
    /// </summary>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.ConfigureWarnings(warnings =>
            warnings.Ignore(CoreEventId.AccidentalScalarCollection)
        );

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
                .Property(a => a.StartPage)
                .HasConversion<string>()
                .HasMaxLength(10)
                .HasDefaultValue(Domain.Accounts.StartPage.Tonight);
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

        modelBuilder.Entity<AccountPassword>(password =>
        {
            password.ToTable("AccountPasswords");
            password.HasKey(p => p.AccountId);
            password.Property(p => p.Hash).HasMaxLength(512);
            password
                .HasOne<Account>()
                .WithOne()
                .HasForeignKey<AccountPassword>(p => p.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordReset>(reset =>
        {
            reset.ToTable("PasswordResets");
            reset.HasKey(r => r.Id);
            reset.HasIndex(r => r.TokenHash).IsUnique();
            reset.HasIndex(r => r.AccountId);
            reset
                .HasOne<Account>()
                .WithMany()
                .HasForeignKey(r => r.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InstanceAdmin>(admin =>
        {
            admin.ToTable("InstanceAdmins");
            admin.HasKey(a => a.AccountId);
            admin
                .HasOne<Account>()
                .WithOne()
                .HasForeignKey<InstanceAdmin>(a => a.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            admin
                .HasOne<Account>()
                .WithMany()
                .HasForeignKey(a => a.GrantedBy)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ServerSettings>(settings =>
        {
            settings.ToTable("ServerSettings", table =>
            {
                table.HasCheckConstraint("CK_ServerSettings_OneRow", "\"Id\" = 1");
                table.HasCheckConstraint(
                    "CK_ServerSettings_SignUpMode",
                    $"\"SignUpMode\" IN ('{ServerSettingNames.Open}', '{ServerSettingNames.InviteOnly}')"
                );
                table.HasCheckConstraint(
                    "CK_ServerSettings_MonthlyModelBudgetUsd",
                    "\"MonthlyModelBudgetUsd\" BETWEEN 0 AND 10000"
                );
                table.HasCheckConstraint(
                    "CK_ServerSettings_ModelCeilingUsd",
                    "\"ModelCeilingUsd\" BETWEEN 0 AND 10000"
                );
                table.HasCheckConstraint(
                    "CK_ServerSettings_HouseholdStorageQuotaMb",
                    "\"HouseholdStorageQuotaMb\" BETWEEN 0 AND 1048576"
                );
            });
            settings.HasKey(s => s.Id);
            settings.Property(s => s.Id).ValueGeneratedNever();
            settings.Property(s => s.MonthlyModelBudgetUsd).HasColumnType("numeric(10,2)");
            settings.Property(s => s.ModelCeilingUsd).HasColumnType("numeric(10,2)");
            settings.Property(s => s.SignUpMode).HasDefaultValue(ServerSettingNames.Open);
        });

        modelBuilder.Entity<SignUpInvite>(invite =>
        {
            invite.ToTable("SignUpInvites");
            invite.HasKey(i => i.Id);
            invite.HasIndex(i => i.TokenHash).IsUnique();
        });

        modelBuilder.Entity<AdminAction>(action =>
        {
            action.ToTable("AdminActions");
            action.HasKey(a => a.Id);
            action.HasIndex(a => a.At);
            action.HasIndex(a => a.AdminAccountId);
            action.HasIndex(a => a.TargetId);
        });

        modelBuilder.Entity<HouseholdDeletionNotice>(notice =>
        {
            notice.ToTable("HouseholdDeletionNotices");
            notice.HasKey(n => n.Id);
            notice.HasIndex(n => n.AccountId);
            notice
                .HasOne<Account>()
                .WithMany()
                .HasForeignKey(n => n.AccountId)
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
            household.ToTable("Households", table =>
            {
                table.HasCheckConstraint(
                    "CK_Households_ModelBudgetUsd",
                    "\"ModelBudgetUsd\" BETWEEN 0 AND 10000"
                );
                table.HasCheckConstraint(
                    "CK_Households_StorageQuotaMb",
                    "\"StorageQuotaMb\" BETWEEN 0 AND 1048576"
                );
            });
            household.HasKey(h => h.Id);
            household.Property(h => h.ModelBudgetUsd).HasColumnType("numeric(10,2)");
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
            eater
                .HasMany(e => e.FoodExclusions)
                .WithOne()
                .HasForeignKey(f => new { f.HouseholdId, f.EaterId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EaterFoodExclusion>(exclusion =>
        {
            exclusion.ToTable("EaterFoodExclusions");
            exclusion.HasKey(f => new
            {
                f.HouseholdId,
                f.EaterId,
                f.FoodId,
            });
            exclusion.Property(f => f.FoodId).HasMaxLength(100);
            exclusion.Property(f => f.Kind).HasConversion<string>().HasMaxLength(10);
        });

        modelBuilder.Entity<Recipe>(recipe =>
        {
            recipe.ToTable("Recipes", table =>
            {
                table.HasCheckConstraint(
                    "CK_Recipes_Minutes",
                    "(\"PrepMinutes\" IS NULL OR \"PrepMinutes\" BETWEEN 1 AND 10080) AND (\"CookMinutes\" IS NULL OR \"CookMinutes\" BETWEEN 1 AND 10080) AND (\"TotalMinutes\" IS NULL OR \"TotalMinutes\" BETWEEN 1 AND 10080)"
                );
                table.HasCheckConstraint(
                    "CK_Recipes_Tags",
                    $"cardinality(\"Tags\") <= {Domain.Recipes.RecipeTags.Max} AND cardinality(\"TagKeys\") = cardinality(\"Tags\")"
                );
            });
            recipe.HasKey(r => new { r.HouseholdId, r.Id });
            recipe.Property(r => r.YieldNumerator).HasColumnType("numeric");
            recipe.Property(r => r.YieldDenominator).HasColumnType("numeric");
            recipe.Property(r => r.YieldNumeratorTo).HasColumnType("numeric");
            recipe.Property(r => r.YieldDenominatorTo).HasColumnType("numeric");
            recipe
                .Property(r => r.YieldUnit)
                .HasMaxLength(Domain.Recipes.RecipeRules.YieldUnitMaxLength);
            recipe
                .PrimitiveCollection(r => r.Notes)
                .HasColumnType("text[]")
                .HasDefaultValueSql("'{}'::text[]");
            recipe
                .PrimitiveCollection(r => r.Tags)
                .HasColumnType("text[]")
                .HasDefaultValueSql("'{}'::text[]");
            recipe
                .PrimitiveCollection(r => r.TagKeys)
                .HasColumnType("text[]")
                .HasDefaultValueSql("'{}'::text[]");
            recipe.HasIndex(r => r.TagKeys).HasMethod("gin");
            recipe.Property(r => r.Title).HasMaxLength(Domain.Recipes.RecipeRules.TitleMaxLength);
            recipe
                .Property(r => r.ProvenanceSourceUrl)
                .HasMaxLength(Domain.Imports.ImportRules.UrlMaxLength);
            recipe.Property(r => r.ProvenanceMethod).HasConversion<string>().HasMaxLength(20);
            recipe.Property(r => r.ProvenanceAiModel).HasMaxLength(300);
            recipe
                .Property(r => r.ProvenanceFileName)
                .HasMaxLength(Domain.Imports.ImportRules.FileNameMaxLength);
            recipe
                .Property(r => r.ProvenanceDriveFileId)
                .HasMaxLength(Domain.Imports.DriveFileIds.MaxLength);
            recipe
                .Property(r => r.ProvenanceAssistantTokenName)
                .HasMaxLength(Domain.AccessTokens.AccessTokenRules.NameMaxLength);
            recipe
                .Property(r => r.CopiedFromHouseholdName)
                .HasMaxLength(Domain.Households.HouseholdRules.NameMaxLength);
            recipe
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(r => r.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
            recipe
                .HasMany(r => r.IngredientGroups)
                .WithOne()
                .HasForeignKey(g => new { g.HouseholdId, g.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
            recipe
                .HasMany(r => r.StepGroups)
                .WithOne()
                .HasForeignKey(g => new { g.HouseholdId, g.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IngredientGroup>(group =>
        {
            group.ToTable("RecipeIngredientGroups");
            group.HasKey(g => new { g.HouseholdId, g.Id });
            group.Property(g => g.Name).HasMaxLength(Domain.Recipes.RecipeRules.GroupNameMaxLength);
            group
                .HasMany(g => g.Lines)
                .WithOne()
                .HasForeignKey(l => new { l.HouseholdId, l.GroupId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IngredientLine>(line =>
        {
            line.ToTable("RecipeIngredientLines", table =>
                table.HasCheckConstraint(
                    "CK_RecipeIngredientLines_Quantity",
                    "(\"QuantityNumerator\" IS NULL AND \"QuantityDenominator\" IS NULL AND \"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL AND \"Unit\" IS NULL) OR (\"QuantityNumerator\" >= 0 AND \"QuantityDenominator\" > 0 AND ((\"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL) OR (\"QuantityToNumerator\" IS NOT NULL AND \"QuantityToDenominator\" IS NOT NULL AND \"QuantityToDenominator\" > 0 AND \"QuantityToNumerator\" * \"QuantityDenominator\" >= \"QuantityNumerator\" * \"QuantityToDenominator\")))"
                )
            );
            line.HasKey(l => new { l.HouseholdId, l.Id });
            line.Property(l => l.Text).HasMaxLength(Domain.Recipes.RecipeRules.LineTextMaxLength);
            line.Property(l => l.QuantityNumerator).HasColumnType("numeric");
            line.Property(l => l.QuantityDenominator).HasColumnType("numeric");
            line.Property(l => l.QuantityToNumerator).HasColumnType("numeric");
            line.Property(l => l.QuantityToDenominator).HasColumnType("numeric");
            line.Property(l => l.Unit).HasMaxLength(20);
            line.Property(l => l.Food).HasMaxLength(Domain.Recipes.RecipeRules.FoodMaxLength);
            line.Property(l => l.Note).HasMaxLength(Domain.Recipes.RecipeRules.NoteMaxLength);
            line.HasIndex(l => new { l.HouseholdId, l.SubRecipeId });
            line.HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(l => new { l.HouseholdId, l.SubRecipeId })
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<StepGroup>(group =>
        {
            group.ToTable("RecipeStepGroups");
            group.HasKey(g => new { g.HouseholdId, g.Id });
            group.Property(g => g.Name).HasMaxLength(Domain.Recipes.RecipeRules.GroupNameMaxLength);
            group
                .HasMany(g => g.Steps)
                .WithOne()
                .HasForeignKey(s => new { s.HouseholdId, s.GroupId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Step>(step =>
        {
            step.ToTable("RecipeSteps");
            step.HasKey(s => new { s.HouseholdId, s.Id });
            step.Property(s => s.Text).HasMaxLength(Domain.Recipes.RecipeRules.StepTextMaxLength);
            step.HasMany(s => s.Links)
                .WithOne()
                .HasForeignKey(l => new { l.HouseholdId, l.StepId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StepIngredientLink>(link =>
        {
            link.ToTable("StepIngredientLinks", table =>
                table.HasCheckConstraint(
                    "CK_StepIngredientLinks_Span",
                    "\"Start\" >= 0 AND \"Length\" >= 1"
                )
            );
            link.HasKey(l => new
            {
                l.HouseholdId,
                l.StepId,
                l.Start,
            });
            link.HasIndex(l => new { l.HouseholdId, l.LineId });
            link.HasOne<IngredientLine>()
                .WithMany()
                .HasForeignKey(l => new { l.HouseholdId, l.LineId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeVersion>(version =>
        {
            version.ToTable("RecipeVersions");
            version.HasKey(v => new { v.RecipeId, v.Version });
            version.Property(v => v.Snapshot).HasColumnType("jsonb");
            version
                .HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(v => new { v.HouseholdId, v.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipePhoto>(photo =>
        {
            photo.ToTable("RecipePhotos");
            photo.HasKey(p => new { p.HouseholdId, p.RecipeId });
            photo.HasIndex(p => new { p.HouseholdId, p.Id }).IsUnique();
            photo.Property(p => p.Format).HasConversion<string>().HasMaxLength(10);
            photo.Property(p => p.State).HasConversion<string>().HasMaxLength(12);
            photo.Property(p => p.Failure).HasConversion<string>().HasMaxLength(12);
            photo.Property(p => p.Placeholder).HasMaxLength(100);
            photo
                .Property(p => p.Variants)
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'[]'::jsonb");
            photo
                .HasOne<Recipe>()
                .WithOne()
                .HasForeignKey<RecipePhoto>(p => new { p.HouseholdId, p.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Cookbook>(cookbook =>
        {
            cookbook.ToTable("Cookbooks");
            cookbook.HasKey(c => new { c.HouseholdId, c.Id });
            cookbook
                .Property(c => c.Name)
                .HasMaxLength(Domain.Cookbooks.CookbookRules.NameMaxLength);
            cookbook
                .Property(c => c.Description)
                .HasMaxLength(Domain.Cookbooks.CookbookRules.DescriptionMaxLength);
            cookbook.Property(c => c.Colour).HasConversion<string>().HasMaxLength(10);
            cookbook
                .HasIndex(c => new { c.HouseholdId, c.NameKey })
                .HasDatabaseName(CookbookEntityNames.NameIndex)
                .IsUnique();
            cookbook
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(c => c.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DifferentRecipePair>(pair =>
        {
            pair.ToTable("DifferentRecipes", table =>
                table.HasCheckConstraint(
                    "CK_DifferentRecipes_Order",
                    "\"FirstRecipeId\" < \"SecondRecipeId\""
                )
            );
            pair.HasKey(p => new
            {
                p.HouseholdId,
                p.FirstRecipeId,
                p.SecondRecipeId,
            });
            pair.HasIndex(p => new { p.HouseholdId, p.SecondRecipeId });
            pair.HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(p => new { p.HouseholdId, p.FirstRecipeId })
                .OnDelete(DeleteBehavior.Cascade);
            pair.HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(p => new { p.HouseholdId, p.SecondRecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CookbookSection>(section =>
        {
            section.ToTable("CookbookSections", table =>
                table.HasCheckConstraint("CK_CookbookSections_Position", "\"Position\" >= 0")
            );
            section.HasKey(s => new
            {
                s.HouseholdId,
                s.CookbookId,
                s.Id,
            });
            section
                .Property(s => s.Name)
                .HasMaxLength(Domain.Cookbooks.CookbookRules.NameMaxLength);
            section
                .HasIndex(s => new
                {
                    s.HouseholdId,
                    s.CookbookId,
                    s.NameKey,
                })
                .HasDatabaseName(CookbookEntityNames.SectionNameIndex)
                .IsUnique();
            section
                .HasOne<Cookbook>()
                .WithMany()
                .HasForeignKey(s => new { s.HouseholdId, s.CookbookId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CookbookRecipe>(placed =>
        {
            placed.ToTable("CookbookRecipes", table =>
                table.HasCheckConstraint("CK_CookbookRecipes_Position", "\"Position\" >= 0")
            );
            placed.HasKey(p => new
            {
                p.HouseholdId,
                p.CookbookId,
                p.RecipeId,
            });
            placed.HasIndex(p => new
            {
                p.HouseholdId,
                p.CookbookId,
                p.Position,
            });
            placed.HasIndex(p => new { p.HouseholdId, p.RecipeId });
            placed
                .HasOne<CookbookSection>()
                .WithMany()
                .HasForeignKey(p => new
                {
                    p.HouseholdId,
                    p.CookbookId,
                    p.SectionId,
                })
                .OnDelete(DeleteBehavior.NoAction);
            placed
                .HasOne<Cookbook>()
                .WithMany()
                .HasForeignKey(p => new { p.HouseholdId, p.CookbookId })
                .OnDelete(DeleteBehavior.Cascade);
            placed
                .HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(p => new { p.HouseholdId, p.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CookbookShare>(share =>
        {
            share.ToTable("CookbookShares");
            share.HasKey(s => new { s.HouseholdId, s.Id });
            share.HasIndex(s => s.TokenHash).IsUnique();
            share.HasIndex(s => new { s.CookbookId, s.SharedWithHouseholdId }).IsUnique();
            share.HasIndex(s => s.SharedWithHouseholdId);
            share
                .Property(s => s.Role)
                .HasConversion<string>()
                .HasMaxLength(10)
                .HasDefaultValue(Domain.CookbookSharing.CookbookShareRole.Viewer);
            share
                .HasOne<Cookbook>()
                .WithMany()
                .HasForeignKey(s => new { s.HouseholdId, s.CookbookId })
                .OnDelete(DeleteBehavior.Cascade);
            share
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(s => s.SharedWithHouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PublicCookbookLink>(link =>
        {
            link.ToTable("PublicCookbookLinks");
            link.HasKey(l => new { l.HouseholdId, l.CookbookId });
            link.Property(l => l.Token).HasMaxLength(43);
            link.HasIndex(l => l.Token).IsUnique();
            link.HasOne<Cookbook>()
                .WithMany()
                .HasForeignKey(l => new { l.HouseholdId, l.CookbookId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PublicRecipeLink>(link =>
        {
            link.ToTable("PublicRecipeLinks");
            link.HasKey(l => new { l.HouseholdId, l.RecipeId });
            link.Property(l => l.Token).HasMaxLength(43);
            link.HasIndex(l => l.Token).IsUnique();
            link.HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(l => new { l.HouseholdId, l.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeComment>(comment =>
        {
            comment.ToTable("RecipeComments");
            comment.HasKey(c => new { c.HouseholdId, c.Id });
            comment
                .Property(c => c.Text)
                .HasMaxLength(Domain.RecipeComments.RecipeCommentRules.TextMaxLength);
            comment.HasIndex(c => new
            {
                c.HouseholdId,
                c.RecipeId,
                c.CookbookId,
                c.WrittenAt,
            });
            comment
                .HasOne<Cookbook>()
                .WithMany()
                .HasForeignKey(c => new { c.HouseholdId, c.CookbookId })
                .OnDelete(DeleteBehavior.Cascade);
            comment
                .HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(c => new { c.HouseholdId, c.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CookbookActivityRead>(read =>
        {
            read.ToTable("CookbookActivityReads");
            read.HasKey(r => new
            {
                r.HouseholdId,
                r.AccountId,
                r.CookbookId,
            });
            read.HasIndex(r => new { r.OwnerHouseholdId, r.CookbookId });
            read.HasOne<Household>()
                .WithMany()
                .HasForeignKey(r => r.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
            read.HasOne<Account>()
                .WithMany()
                .HasForeignKey(r => r.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            read.HasOne<Cookbook>()
                .WithMany()
                .HasForeignKey(r => new { r.OwnerHouseholdId, r.CookbookId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeView>(view =>
        {
            view.ToTable("RecipeViews");
            view.HasKey(v => new
            {
                v.HouseholdId,
                v.AccountId,
                v.RecipeId,
            });
            view.HasIndex(v => new { v.HouseholdId, v.RecipeId });
            view.HasOne<Member>()
                .WithMany()
                .HasForeignKey(v => new { v.HouseholdId, v.AccountId })
                .OnDelete(DeleteBehavior.Cascade);
            view.HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(v => new { v.HouseholdId, v.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CookLogEntry>(entry =>
        {
            entry.ToTable("CookLogEntries", table =>
                table.HasCheckConstraint(
                    "CK_CookLogEntries_Scale",
                    $"\"ScaleNumerator\" BETWEEN 1 AND {Domain.CookLog.CookLogRules.ScalePartMax} AND \"ScaleDenominator\" BETWEEN 1 AND {Domain.CookLog.CookLogRules.ScalePartMax}"
                )
            );
            entry.HasKey(e => new { e.HouseholdId, e.Id });
            entry.Property(e => e.CookedOn).HasColumnType("date");
            entry.Property(e => e.Note).HasMaxLength(Domain.CookLog.CookLogRules.NoteMaxLength);
            entry.HasIndex(e => new
            {
                e.HouseholdId,
                e.RecipeId,
                e.CookedOn,
            });
            entry
                .HasIndex(e => new { e.HouseholdId, e.PlannedMealId })
                .IsUnique()
                .HasFilter("\"PlannedMealId\" IS NOT NULL");
            entry
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(e => e.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
            entry
                .HasOne<Recipe>()
                .WithMany()
                .HasForeignKey(e => new { e.HouseholdId, e.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CookLogVerdict>(verdict =>
        {
            verdict.ToTable("CookLogVerdicts");
            verdict.HasKey(v => new
            {
                v.HouseholdId,
                v.EntryId,
                v.EaterId,
            });
            verdict.Property(v => v.EaterName).HasMaxLength(Domain.Eaters.EaterRules.NameMaxLength);
            verdict.Property(v => v.Verdict).HasConversion<string>().HasMaxLength(10);
            verdict
                .Property(v => v.Note)
                .HasMaxLength(Domain.CookLog.CookLogRules.VerdictNoteMaxLength);
            verdict
                .HasOne<CookLogEntry>()
                .WithMany()
                .HasForeignKey(v => new { v.HouseholdId, v.EntryId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShoppingList>(list =>
        {
            list.ToTable("ShoppingLists");
            list.HasKey(l => l.HouseholdId);
            list.HasOne<Household>()
                .WithMany()
                .HasForeignKey(l => l.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShoppingItem>(item =>
        {
            item.ToTable("ShoppingItems", table =>
                table.HasCheckConstraint(
                    "CK_ShoppingItems_Amount",
                    "(\"AmountNumerator\" IS NULL AND \"AmountDenominator\" IS NULL AND \"AmountToNumerator\" IS NULL AND \"AmountToDenominator\" IS NULL AND \"AmountUnit\" IS NULL) OR (\"AmountNumerator\" IS NOT NULL AND \"AmountDenominator\" IS NOT NULL AND \"AmountNumerator\" > 0 AND \"AmountDenominator\" > 0 AND ((\"AmountToNumerator\" IS NULL AND \"AmountToDenominator\" IS NULL) OR (\"AmountToNumerator\" IS NOT NULL AND \"AmountToDenominator\" IS NOT NULL AND \"AmountToDenominator\" > 0 AND \"AmountToNumerator\" * \"AmountDenominator\" >= \"AmountNumerator\" * \"AmountToDenominator\")))"
                )
            );
            item.HasKey(i => new { i.HouseholdId, i.Id });
            item.Property(i => i.FoodId).HasMaxLength(100);
            item.Property(i => i.Text)
                .HasMaxLength(Domain.Shopping.ShoppingListRules.TextMaxLength);
            item.Property(i => i.AmountNumerator).HasColumnType("numeric");
            item.Property(i => i.AmountDenominator).HasColumnType("numeric");
            item.Property(i => i.AmountToNumerator).HasColumnType("numeric");
            item.Property(i => i.AmountToDenominator).HasColumnType("numeric");
            item.Property(i => i.AmountUnit).HasMaxLength(20);
            item.HasIndex(i => new { i.HouseholdId, i.Position });
            item.HasOne<ShoppingList>()
                .WithMany()
                .HasForeignKey(i => i.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShoppingContribution>(contribution =>
        {
            contribution.ToTable("ShoppingContributions", table =>
                table.HasCheckConstraint(
                    "CK_ShoppingContributions_Quantity",
                    "(\"QuantityNumerator\" IS NULL AND \"QuantityDenominator\" IS NULL AND \"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL AND \"Unit\" IS NULL) OR (\"QuantityNumerator\" >= 0 AND \"QuantityDenominator\" > 0 AND ((\"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL) OR (\"QuantityToNumerator\" IS NOT NULL AND \"QuantityToDenominator\" IS NOT NULL AND \"QuantityToDenominator\" > 0 AND \"QuantityToNumerator\" * \"QuantityDenominator\" >= \"QuantityNumerator\" * \"QuantityToDenominator\")))"
                )
            );
            contribution.HasKey(c => new { c.HouseholdId, c.Id });
            contribution
                .Property(c => c.RecipeTitle)
                .HasMaxLength(Domain.Recipes.RecipeRules.TitleMaxLength);
            contribution
                .Property(c => c.LineText)
                .HasMaxLength(Domain.Shopping.ShoppingListRules.TextMaxLength);
            contribution.Property(c => c.QuantityNumerator).HasColumnType("numeric");
            contribution.Property(c => c.QuantityDenominator).HasColumnType("numeric");
            contribution.Property(c => c.QuantityToNumerator).HasColumnType("numeric");
            contribution.Property(c => c.QuantityToDenominator).HasColumnType("numeric");
            contribution.Property(c => c.Unit).HasMaxLength(20);
            contribution.Property(c => c.ScaleNumerator).HasColumnType("numeric");
            contribution.Property(c => c.ScaleDenominator).HasColumnType("numeric");
            contribution.HasIndex(c => new
            {
                c.HouseholdId,
                c.ItemId,
                c.Position,
            });
            contribution.HasIndex(c => new { c.HouseholdId, c.RecipeId });
            contribution
                .HasOne<ShoppingItem>()
                .WithMany()
                .HasForeignKey(c => new { c.HouseholdId, c.ItemId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HouseholdPantry>(pantry =>
        {
            pantry.ToTable("Pantries");
            pantry.HasKey(p => p.HouseholdId);
            pantry.Property(p => p.Version).HasDefaultValue(0L);
            pantry
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(p => p.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PantryLocation>(location =>
        {
            location.ToTable("PantryLocations");
            location.HasKey(l => new { l.HouseholdId, l.Id });
            location
                .Property(l => l.Name)
                .HasColumnType("citext")
                .HasMaxLength(Domain.Pantry.PantryRules.NameMaxLength);
            location.HasIndex(l => new { l.HouseholdId, l.Name }).IsUnique();
            location.HasIndex(l => new { l.HouseholdId, l.Position });
            location
                .HasOne<HouseholdPantry>()
                .WithMany()
                .HasForeignKey(l => l.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PantryStock>(stock =>
        {
            stock.ToTable("PantryStocks", table =>
            {
                table.HasCheckConstraint(
                    "CK_PantryStocks_Amount",
                    "(\"AmountNumerator\" IS NULL AND \"AmountDenominator\" IS NULL AND \"AmountUnit\" IS NULL) OR (\"AmountNumerator\" > 0 AND \"AmountDenominator\" > 0)"
                );
                table.HasCheckConstraint(
                    "CK_PantryStocks_FoodOrOwnName",
                    "(\"FoodId\" IS NULL) <> (\"OwnName\" IS NULL)"
                );
            });
            stock.HasKey(s => new { s.HouseholdId, s.Id });
            stock.Property(s => s.FoodId).HasMaxLength(100);
            stock.Property(s => s.OwnName).HasMaxLength(100);
            stock.Property(s => s.State).HasConversion<string>().HasMaxLength(10);
            stock.Property(s => s.AmountNumerator).HasColumnType("numeric");
            stock.Property(s => s.AmountDenominator).HasColumnType("numeric");
            stock.Property(s => s.AmountUnit).HasMaxLength(20);
            stock.Property(s => s.UseBy).HasColumnType("date");
            stock
                .HasIndex(s => new
                {
                    s.HouseholdId,
                    s.LocationId,
                    s.FoodId,
                })
                .IsUnique();
            stock
                .HasOne<PantryLocation>()
                .WithMany()
                .HasForeignKey(s => new { s.HouseholdId, s.LocationId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PantryBarcode>(barcode =>
        {
            barcode.ToTable("PantryBarcodes");
            barcode.HasKey(b => new { b.HouseholdId, b.Barcode });
            barcode.Property(b => b.Barcode).HasMaxLength(13);
            barcode.Property(b => b.FoodId).HasMaxLength(100);
            barcode
                .HasOne<HouseholdPantry>()
                .WithMany()
                .HasForeignKey(b => b.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HouseholdFoodWeight>(weight =>
        {
            weight.ToTable("HouseholdFoodWeights", table =>
                table.HasCheckConstraint("CK_HouseholdFoodWeights_Grams", "\"Grams\" > 0")
            );
            weight.HasKey(w => new { w.HouseholdId, w.Id });
            weight.Property(w => w.FoodId).HasMaxLength(100);
            weight.Property(w => w.Measure).HasMaxLength(20);
            weight.Property(w => w.Preparation).HasMaxLength(30);
            weight.Property(w => w.Grams).HasColumnType("numeric(8,1)");
            weight
                .HasIndex(w => new
                {
                    w.HouseholdId,
                    w.FoodId,
                    w.Measure,
                    w.Preparation,
                })
                .AreNullsDistinct(false)
                .IsUnique();
            weight
                .HasIndex(
                    w => new
                    {
                        w.HouseholdId,
                        w.FoodId,
                        w.Preparation,
                    },
                    "IX_HouseholdFoodWeights_OneVolume"
                )
                .AreNullsDistinct(false)
                .HasFilter("\"Measure\" IN ('cup', 'tbsp', 'tsp', 'floz')")
                .IsUnique();
            weight
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(w => w.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WeekPlan>(plan =>
        {
            plan.ToTable("WeekPlans", table =>
                table.HasCheckConstraint(
                    "CK_WeekPlans_Monday",
                    "EXTRACT(ISODOW FROM \"Monday\") = 1"
                )
            );
            plan.HasKey(p => new { p.HouseholdId, p.Monday });
            plan.HasOne<Household>()
                .WithMany()
                .HasForeignKey(p => p.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlannedMeal>(meal =>
        {
            meal.ToTable("PlannedMeals", table =>
            {
                table.HasCheckConstraint("CK_PlannedMeals_Position", "\"Position\" >= 0");
                table.HasCheckConstraint(
                    "CK_PlannedMeals_Day",
                    "\"Day\" >= \"Monday\" AND \"Day\" <= \"Monday\" + 6"
                );
                table.HasCheckConstraint(
                    "CK_PlannedMeals_Kind",
                    "(\"Kind\" = 'Recipe' AND \"RecipeId\" IS NOT NULL AND \"LeftoversOf\" IS NULL AND \"CustomTitle\" IS NULL) OR (\"Kind\" = 'EatingOut' AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NULL AND \"CustomTitle\" IS NULL) OR (\"Kind\" = 'Leftovers' AND \"RecipeId\" IS NULL AND \"CustomTitle\" IS NULL) OR (\"Kind\" = 'Custom' AND \"CustomTitle\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NULL)"
                );
                table.HasCheckConstraint(
                    "CK_PlannedMeals_Scale",
                    "\"ScaleNumerator\" > 0 AND \"ScaleDenominator\" > 0"
                );
                table.HasCheckConstraint(
                    "CK_PlannedMeals_ShoppedScale",
                    "(\"ShoppedScaleNumerator\" IS NULL AND \"ShoppedScaleDenominator\" IS NULL) OR (\"ShoppedScaleNumerator\" IS NOT NULL AND \"ShoppedScaleDenominator\" IS NOT NULL AND \"ShoppedScaleNumerator\" > 0 AND \"ShoppedScaleDenominator\" > 0)"
                );
            });
            meal.HasKey(m => new { m.HouseholdId, m.Id });
            meal.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);
            meal.Property(m => m.CustomTitle)
                .HasMaxLength(Domain.Planning.WeekPlanRules.CustomTitleMaxLength);
            meal.Property(m => m.RecipeTitle)
                .HasMaxLength(Domain.Recipes.RecipeRules.TitleMaxLength);
            meal.Property(m => m.Note).HasMaxLength(Domain.Planning.WeekPlanRules.NoteMaxLength);
            meal.Property(m => m.ScaleNumerator).HasColumnType("numeric");
            meal.Property(m => m.ScaleDenominator).HasColumnType("numeric");
            meal.Property(m => m.ShoppedScaleNumerator).HasColumnType("numeric");
            meal.Property(m => m.ShoppedScaleDenominator).HasColumnType("numeric");
            meal.HasIndex(m => new
            {
                m.HouseholdId,
                m.Monday,
                m.Day,
                m.Position,
            });
            meal.HasIndex(m => new
            {
                m.HouseholdId,
                m.RecipeId,
                m.Day,
            });
            meal.HasOne<WeekPlan>()
                .WithMany()
                .HasForeignKey(m => new { m.HouseholdId, m.Monday })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Menu>(menu =>
        {
            menu.ToTable("Menus");
            menu.HasKey(m => new { m.HouseholdId, m.Id });
            menu.Property(m => m.Name).HasMaxLength(Domain.Menus.MenuRules.NameMaxLength);
            menu.HasIndex(m => new
            {
                m.HouseholdId,
                m.Date,
                m.ServeTime,
            });
            menu.HasOne<Household>()
                .WithMany()
                .HasForeignKey(m => m.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MenuDish>(dish =>
        {
            dish.ToTable("MenuDishes", table =>
            {
                table.HasCheckConstraint("CK_MenuDishes_Position", "\"Position\" >= 0");
                table.HasCheckConstraint(
                    "CK_MenuDishes_Scale",
                    "\"ScaleNumerator\" > 0 AND \"ScaleDenominator\" > 0"
                );
            });
            dish.HasKey(d => new { d.HouseholdId, d.Id });
            dish.Property(d => d.RecipeTitle)
                .HasMaxLength(Domain.Recipes.RecipeRules.TitleMaxLength);
            dish.Property(d => d.ScaleNumerator).HasColumnType("numeric");
            dish.Property(d => d.ScaleDenominator).HasColumnType("numeric");
            dish.HasIndex(d => new
            {
                d.HouseholdId,
                d.MenuId,
                d.Position,
            });
            dish.HasOne<Menu>()
                .WithMany()
                .HasForeignKey(d => new { d.HouseholdId, d.MenuId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ArchiveRestore>(restore =>
        {
            restore.ToTable("ArchiveRestores");
            restore.HasKey(r => new { r.HouseholdId, r.Id });
            restore.HasIndex(r => new { r.HouseholdId, r.StartedAt });
            restore
                .Property(r => r.FileName)
                .HasMaxLength(Domain.Archives.ArchiveRules.FileNameMaxLength);
            restore.Property(r => r.Status).HasConversion<string>().HasMaxLength(12);
            restore.Property(r => r.Failure).HasConversion<string>().HasMaxLength(30);
            restore.Property(r => r.Summary).HasColumnType("jsonb");
            restore
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(r => r.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeSearch>(search =>
        {
            search.ToTable("RecipeSearch");
            search.HasKey(s => new { s.HouseholdId, s.RecipeId });
            search.Property(s => s.Vector).HasColumnType("tsvector");
            search.HasIndex(s => s.Vector).HasMethod("gin");
            search.HasIndex(s => s.Text).HasMethod("gin").HasOperators("gin_trgm_ops");
            search
                .PrimitiveCollection(s => s.FoodLineIds)
                .HasColumnType("uuid[]")
                .HasDefaultValueSql("'{}'::uuid[]");
            search
                .PrimitiveCollection(s => s.FoodNames)
                .HasColumnType("text[]")
                .HasDefaultValueSql("'{}'::text[]");
            search
                .Property(s => s.FoodVector)
                .HasColumnType("tsvector")
                .HasDefaultValueSql("''::tsvector");
            search.Property(s => s.FoodText).HasDefaultValueSql("''");
            search.HasIndex(s => s.FoodVector).HasMethod("gin");
            search.HasIndex(s => s.FoodText).HasMethod("gin").HasOperators("gin_trgm_ops");
            search
                .HasOne<Recipe>()
                .WithOne()
                .HasForeignKey<RecipeSearch>(s => new { s.HouseholdId, s.RecipeId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Foods.Food>(food =>
        {
            food.ToTable("Foods");
            food.HasKey(f => f.Id);
            food.Property(f => f.Id).HasMaxLength(100);
            food.Property(f => f.Name).HasMaxLength(200);
            food.Property(f => f.Unsized).HasMaxLength(20);
            food.Property(f => f.Calories).HasColumnType("numeric");
            food.Property(f => f.Fat).HasColumnType("numeric");
            food.Property(f => f.SaturatedFat).HasColumnType("numeric");
            food.Property(f => f.Carbohydrate).HasColumnType("numeric");
            food.Property(f => f.Fiber).HasColumnType("numeric");
            food.Property(f => f.Sugars).HasColumnType("numeric");
            food.Property(f => f.Protein).HasColumnType("numeric");
            food.Property(f => f.Sodium).HasColumnType("numeric");
            food.Property(f => f.ScaleMode).HasConversion<string>().HasMaxLength(10);
            food.Property(f => f.Category).HasConversion<string>().HasMaxLength(30);
            food.Property(f => f.Aisle).HasConversion<string>().HasMaxLength(30);
            food.HasMany(f => f.Names)
                .WithOne()
                .HasForeignKey(n => n.FoodId)
                .OnDelete(DeleteBehavior.Cascade);
            food.HasMany(f => f.Portions)
                .WithOne()
                .HasForeignKey(p => p.FoodId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FoodPortion>(portion =>
        {
            portion.ToTable("FoodPortions");
            portion.HasKey(p => new { p.FoodId, p.Position });
            portion.Property(p => p.FoodId).HasMaxLength(100);
            portion.Property(p => p.Measure).HasMaxLength(20);
            portion.Property(p => p.Preparation).HasMaxLength(20);
            portion.Property(p => p.Amount).HasColumnType("numeric");
            portion.Property(p => p.Grams).HasColumnType("numeric");
            portion.Property(p => p.Source).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<FoodName>(name =>
        {
            name.ToTable("FoodNames");
            name.HasKey(n => new { n.FoodId, n.Position });
            name.Property(n => n.FoodId).HasMaxLength(100);
            name.Property(n => n.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<FoodSeedState>(state =>
        {
            state.ToTable("FoodSeedStates");
            state.HasKey(s => s.Id);
            state.Property(s => s.Id).ValueGeneratedNever();
            state.Property(s => s.Hash).HasMaxLength(64);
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

        modelBuilder.Entity<CalendarFeed>(feed =>
        {
            feed.ToTable("CalendarFeeds");
            feed.HasKey(f => f.HouseholdId);
            feed.HasIndex(f => f.SecretHash).IsUnique();
            feed.HasOne<Household>()
                .WithOne()
                .HasForeignKey<CalendarFeed>(f => f.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AccessToken>(token =>
        {
            token.ToTable("AccessTokens");
            token.HasKey(t => t.Id);
            token.Property(t => t.Name).HasMaxLength(60);
            token.Property(t => t.Permissions).HasDefaultValue(0);
            token.HasIndex(t => t.SecretHash).IsUnique();
            token.HasIndex(t => new { t.HouseholdId, t.AccountId });
            token
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(t => t.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
            token
                .HasOne<Account>()
                .WithMany()
                .HasForeignKey(t => t.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Import>(import =>
        {
            import.ToTable("Imports");
            import.HasKey(i => new { i.HouseholdId, i.Id });
            import.Property(i => i.SourceUrl).HasMaxLength(Domain.Imports.ImportRules.UrlMaxLength);
            import
                .Property(i => i.SourceKind)
                .HasConversion<string>()
                .HasMaxLength(10)
                .HasDefaultValue(Domain.Imports.ImportSourceKind.Url);
            import
                .Property(i => i.FileName)
                .HasMaxLength(Domain.Imports.ImportRules.FileNameMaxLength);
            import.Property(i => i.DriveFileId).HasMaxLength(Domain.Imports.DriveFileIds.MaxLength);
            import
                .Property(i => i.PartTitle)
                .HasMaxLength(Domain.Recipes.RecipeRules.TitleMaxLength);
            import
                .HasIndex(i => new
                {
                    i.HouseholdId,
                    i.ParentId,
                    i.PartIndex,
                })
                .IsUnique()
                .HasFilter(
                    "\"ParentId\" IS NOT NULL AND \"Status\" NOT IN ('Discarded', 'RecipeDeleted')"
                );
            import.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
            import.Property(i => i.Failure).HasConversion<string>().HasMaxLength(30);
            import.Property(i => i.SnapshotFinalUrl).HasMaxLength(2048);
            import.Property(i => i.SnapshotSha256).HasMaxLength(64);
            import.Property(i => i.SnapshotContentType).HasMaxLength(100);
            import.Property(i => i.SnapshotCharset).HasMaxLength(100);
            import.Property(i => i.ImageState).HasConversion<string>().HasMaxLength(10);
            import.Property(i => i.ImageFailure).HasConversion<string>().HasMaxLength(30);
            import.Property(i => i.ImageFormat).HasConversion<string>().HasMaxLength(10);
            import.Property(i => i.Draft).HasColumnType("jsonb");
            import
                .HasOne<Household>()
                .WithMany()
                .HasForeignKey(i => i.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ModelCall>(call =>
        {
            call.ToTable("ModelCalls");
            call.HasKey(c => new { c.HouseholdId, c.Id });
            call.HasIndex(c => new { c.HouseholdId, c.At });
            call.Property(c => c.Capability).HasConversion<string>().HasMaxLength(30);
            call.Property(c => c.Model).HasMaxLength(200);
            call.Property(c => c.CostUsd).HasColumnType("numeric");
            call.HasOne<Household>()
                .WithMany()
                .HasForeignKey(c => c.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HouseholdModelKey>(key =>
        {
            key.ToTable("HouseholdModelKeys");
            key.HasKey(k => k.HouseholdId);
            key.Property(k => k.Provider).HasMaxLength(30);
            key.Property(k => k.Region)
                .HasMaxLength(Domain.Models.HouseholdModelKey.RegionMaxLength);
            key.Property(k => k.Address)
                .HasMaxLength(Domain.Models.HouseholdModelKey.AddressMaxLength);
            key.Property(k => k.Model).HasMaxLength(Domain.Models.HouseholdModelKey.ModelMaxLength);
            key.HasOne<Household>()
                .WithOne()
                .HasForeignKey<HouseholdModelKey>(k => k.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoredBlob>(blob =>
        {
            blob.ToTable("StoredBlobs");
            blob.HasKey(b => new { b.HouseholdId, b.BlobId });
            blob.Property(b => b.Kind).HasConversion<string>().HasMaxLength(20);
            blob.HasOne<Household>()
                .WithMany()
                .HasForeignKey(b => b.HouseholdId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StorageCheck>(check =>
        {
            check.ToTable("StorageChecks");
            check.HasKey(c => c.Id);
            check.HasIndex(c => new { c.Kind, c.RanAt });
            check.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.UseOpenIddict<OAuthClient, OAuthGrant, OAuthScope, OAuthToken, Guid>();
        modelBuilder.Entity<OAuthClient>(client =>
        {
            client.ToTable("OAuthClients");
            // The client_id is the address of the client's document.
            client.Property(c => c.ClientId).HasMaxLength(2048);
        });
        modelBuilder.Entity<OAuthSigningKey>(key =>
        {
            key.ToTable("OAuthSigningKeys");
            key.HasKey(k => k.Id);
        });
        modelBuilder.Entity<DataProtectionKey>(key =>
        {
            key.ToTable("DataProtectionKeys");
            key.HasKey(k => k.Name);
        });
        modelBuilder.Entity<OAuthGrant>(grant =>
        {
            grant.ToTable("OAuthGrants");
            grant.Property(g => g.PhoneName).HasMaxLength(PhoneNames.MaxLength);
        });
        modelBuilder.Entity<OAuthScope>().ToTable("OAuthScopes");
        modelBuilder.Entity<OAuthToken>().ToTable("OAuthTokens");

        modelBuilder.Entity<Household>().HasQueryFilter(h => h.Id == CurrentHouseholdId);
        foreach (var type in modelBuilder.Model.GetEntityTypes())
            if (
                type.BaseType is null
                && HouseholdScopeProperties.FindHouseholdProperty(type) is { Name: "HouseholdId" }
            )
                FilterMethod.MakeGenericMethod(type.ClrType).Invoke(this, [modelBuilder]);
    }

    private static readonly System.Reflection.MethodInfo FilterMethod =
        typeof(KungFoodDbContext).GetMethod(
            nameof(FilterToCurrentHousehold),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
        )!;

    private void FilterToCurrentHousehold<T>(ModelBuilder modelBuilder)
        where T : class =>
        modelBuilder
            .Entity<T>()
            .HasQueryFilter(e => EF.Property<Guid>(e, "HouseholdId") == CurrentHouseholdId);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RefuseOtherHouseholds();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    )
    {
        RefuseOtherHouseholds();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void RefuseOtherHouseholds()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (
                entry.State
                is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
            )
                continue;
            if (HouseholdScopeProperties.FindHouseholdProperty(entry.Metadata) is not { } property)
                continue;

            var member = entry.Property(property.Name);
            var values = entry.State switch
            {
                EntityState.Added => [member.CurrentValue],
                EntityState.Deleted => [member.OriginalValue],
                _ => new[] { member.CurrentValue, member.OriginalValue },
            };
            if (values.Any(v => v is not Guid id || id != CurrentHouseholdId))
                throw new InvalidOperationException(
                    $"{entry.Metadata.DisplayName()} row is not in the household this context is working in."
                );
        }
    }
}
