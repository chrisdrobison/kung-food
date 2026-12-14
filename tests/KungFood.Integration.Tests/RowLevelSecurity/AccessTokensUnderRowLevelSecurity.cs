using System.Text;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class AccessTokensUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Made = new(2026, 12, 10, 6, 41, 21, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2026, 12, 14);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_hash_finds_its_owner_and_the_list_and_revoke_of_another_household_see_and_change_nothing()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var hash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var token = Token(seeded.HouseholdA, seeded.AccountA);
        await tokens.AddAsync(seeded.HouseholdA, token, hash, AccessTokenRules.MaxPerMember);

        var owner = await tokens.FindAsync(hash);
        var theirs = await tokens.ListAsync(seeded.HouseholdB, seeded.AccountA);
        var revoked = await tokens.RevokeAsync(seeded.HouseholdB, seeded.AccountA, token.Id);
        var unknown = await tokens.FindAsync(
            AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!
        );

        await Assert
            .That(owner)
            .IsEqualTo(
                new AccessTokenOwner(
                    token.Id,
                    seeded.AccountA,
                    seeded.HouseholdA,
                    token.Permissions,
                    token.Name
                )
            );
        await Assert.That(unknown).IsNull();
        await Assert.That(theirs).IsEmpty();
        await Assert.That(revoked).IsFalse();
        await Assert
            .That((await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA)).Single().Id)
            .IsEqualTo(token.Id);
    }

    [Test]
    public async Task A_tokens_permission_is_kept_listed_and_found_by_its_hash_and_a_token_made_without_one_is_read_only()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var shopperHash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var readerHash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var shopper = Token(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenPermissions.ChangeShoppingList,
        };
        var reader = Token(seeded.HouseholdA, seeded.AccountA);
        await tokens.AddAsync(seeded.HouseholdA, shopper, shopperHash, 10);
        await tokens.AddAsync(seeded.HouseholdA, reader, readerHash, 10);

        var foundShopper = await tokens.FindAsync(shopperHash);
        var foundReader = await tokens.FindAsync(readerHash);
        var listed = await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA);

        await Assert
            .That(foundShopper!.Permissions)
            .IsEqualTo(AccessTokenPermissions.ChangeShoppingList);
        await Assert.That(foundReader!.Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
        await Assert
            .That(listed.Single(t => t.Id == shopper.Id).Permissions)
            .IsEqualTo(AccessTokenPermissions.ChangeShoppingList);
        await Assert
            .That(listed.Single(t => t.Id == reader.Id).Permissions)
            .IsEqualTo(AccessTokenPermissions.ReadOnly);
    }

    [Test]
    public async Task A_token_that_may_change_the_meal_plan_or_both_keeps_that_through_the_database()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var plannerHash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var bothHash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var planner = Token(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenPermissions.ChangeWeekPlan,
        };
        var both = Token(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions =
                AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan,
        };
        await tokens.AddAsync(seeded.HouseholdA, planner, plannerHash, 10);
        await tokens.AddAsync(seeded.HouseholdA, both, bothHash, 10);

        var foundPlanner = await tokens.FindAsync(plannerHash);
        var foundBoth = await tokens.FindAsync(bothHash);
        var listed = await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA);
        var otherHousehold = await tokens.ListAsync(seeded.HouseholdB, seeded.AccountA);

        await Assert.That((int)foundPlanner!.Permissions).IsEqualTo(2);
        await Assert.That((int)foundBoth!.Permissions).IsEqualTo(3);
        await Assert.That((int)listed.Single(t => t.Id == planner.Id).Permissions).IsEqualTo(2);
        await Assert.That((int)listed.Single(t => t.Id == both.Id).Permissions).IsEqualTo(3);
        await Assert.That(otherHousehold).IsEmpty();
    }

    [Test]
    public async Task A_token_that_may_change_recipes_alone_or_with_the_others_keeps_that_and_its_name_through_the_database()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var writerHash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var allHash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var writer = Token(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenPermissions.ChangeRecipes,
        };
        var all = Token(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenRules.AllPermissions,
        };
        await tokens.AddAsync(seeded.HouseholdA, writer, writerHash, 10);
        await tokens.AddAsync(seeded.HouseholdA, all, allHash, 10);

        var foundWriter = await tokens.FindAsync(writerHash);
        var foundAll = await tokens.FindAsync(allHash);
        var listed = await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA);

        await Assert.That((int)foundWriter!.Permissions).IsEqualTo(4);
        await Assert.That(foundWriter.Name).IsEqualTo(writer.Name);
        await Assert.That((int)foundAll!.Permissions).IsEqualTo(7);
        await Assert.That((int)listed.Single(t => t.Id == writer.Id).Permissions).IsEqualTo(4);
        await Assert.That((int)listed.Single(t => t.Id == all.Id).Permissions).IsEqualTo(7);
    }

    [Test]
    public async Task A_token_row_inserted_without_a_permission_as_every_token_before_this_column_is_read_only()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var hash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        await using (var admin = await Databases.Open(System, Databases.AdminResource))
            await Databases.Run(
                admin,
                "INSERT INTO \"AccessTokens\" (\"Id\", \"HouseholdId\", \"AccountId\", \"Name\", \"SecretHash\", \"CreatedAt\") VALUES (@id, @household, @account, 'Old', @hash, @made)",
                ("id", Guid.NewGuid()),
                ("household", seeded.HouseholdA),
                ("account", seeded.AccountA),
                ("hash", hash),
                ("made", Made)
            );

        var found = await tokens.FindAsync(hash);

        await Assert.That(found!.Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
    }

    [Test]
    public async Task A_revoked_token_is_found_no_more_and_a_member_sees_only_their_own_tokens()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var hash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        var token = Token(seeded.HouseholdA, seeded.AccountA);
        await tokens.AddAsync(seeded.HouseholdA, token, hash, AccessTokenRules.MaxPerMember);

        var otherMember = await tokens.ListAsync(seeded.HouseholdA, seeded.AccountB);
        var stolen = await tokens.RevokeAsync(seeded.HouseholdA, seeded.AccountB, token.Id);
        var revoked = await tokens.RevokeAsync(seeded.HouseholdA, seeded.AccountA, token.Id);

        await Assert.That(otherMember).IsEmpty();
        await Assert.That(stolen).IsFalse();
        await Assert.That(revoked).IsTrue();
        await Assert.That(await tokens.FindAsync(hash)).IsNull();
    }

    [Test]
    public async Task The_limit_holds_per_member_and_last_used_is_set_once_in_the_interval()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        for (var i = 0; i < 3; i++)
            await tokens.AddAsync(
                seeded.HouseholdA,
                Token(seeded.HouseholdA, seeded.AccountA),
                AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!,
                3
            );
        var fourth = await tokens.AddAsync(
            seeded.HouseholdA,
            Token(seeded.HouseholdA, seeded.AccountA),
            AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!,
            3
        );
        var first = (await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA)).First();

        await tokens.TouchAsync(seeded.HouseholdA, first.Id, Made, TimeSpan.FromMinutes(1));
        await tokens.TouchAsync(
            seeded.HouseholdA,
            first.Id,
            Made.AddSeconds(30),
            TimeSpan.FromMinutes(1)
        );
        var once = (await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA)).Single(t =>
            t.Id == first.Id
        );
        await tokens.TouchAsync(
            seeded.HouseholdA,
            first.Id,
            Made.AddMinutes(2),
            TimeSpan.FromMinutes(1)
        );
        var again = (await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA)).Single(t =>
            t.Id == first.Id
        );

        await Assert.That(fourth).IsFalse();
        await Assert
            .That((await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA)).Count)
            .IsEqualTo(3);
        await Assert.That(once.LastUsedAt).IsEqualTo(Made);
        await Assert.That(again.LastUsedAt).IsEqualTo(Made.AddMinutes(2));
    }

    [Test]
    public async Task Only_the_hash_of_the_secret_is_stored()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var secret = AccessTokenRules.NewSecret();
        var hash = AccessTokenRules.HashOf(secret)!;
        await tokens.AddAsync(
            seeded.HouseholdA,
            Token(seeded.HouseholdA, seeded.AccountA),
            hash,
            10
        );

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        var stored = await Databases.Scalar<byte[]>(
            admin,
            "SELECT \"SecretHash\" FROM \"AccessTokens\" WHERE \"HouseholdId\" = @household",
            ("household", seeded.HouseholdA)
        );
        var columns = await Databases.Scalar<long>(
            admin,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'AccessTokens'"
        );

        await Assert.That(stored).IsEquivalentTo(hash);
        await Assert.That(stored.Length).IsEqualTo(32);
        await Assert.That(columns).IsEqualTo(8L);
        await Assert.That(stored).IsNotEquivalentTo(Encoding.ASCII.GetBytes(secret));
    }

    [Test]
    [HouseholdScoping.RowLevelSecurityOnly]
    public async Task A_secret_hash_alone_reveals_one_token_row_and_changes_nothing()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        var hash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        await using (var scope = services.CreateAsyncScope())
        {
            var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
            await tokens.AddAsync(
                seeded.HouseholdA,
                Token(seeded.HouseholdA, seeded.AccountA),
                hash,
                10
            );
            await tokens.AddAsync(
                seeded.HouseholdB,
                Token(seeded.HouseholdB, seeded.AccountB),
                AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!,
                10
            );
        }

        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var unset = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"AccessTokens\""
        );
        await Databases.Run(
            connection,
            "SELECT set_config('kungfood.access_token_hash', @hash, true)",
            ("hash", Convert.ToHexStringLower(hash))
        );
        var right = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"AccessTokens\""
        );
        var recipes = await Databases.Scalar<long>(connection, "SELECT count(*) FROM \"Recipes\"");
        var updated = await Databases.Run(connection, "UPDATE \"AccessTokens\" SET \"Name\" = 'x'");
        var deleted = await Databases.Run(connection, "DELETE FROM \"AccessTokens\"");

        await Assert.That(unset).IsEqualTo(0L);
        await Assert.That(right).IsEqualTo(1L);
        await Assert.That(recipes).IsEqualTo(0L);
        await Assert.That(updated).IsEqualTo(0);
        await Assert.That(deleted).IsEqualTo(0);
    }

    [Test]
    [HouseholdScoping.RowLevelSecurityOnly]
    public async Task Finding_an_owner_by_hash_leaves_no_setting_behind()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        var hash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        await using (var scope = services.CreateAsyncScope())
        {
            var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
            await tokens.AddAsync(
                seeded.HouseholdA,
                Token(seeded.HouseholdA, seeded.AccountA),
                hash,
                10
            );
            await tokens.FindAsync(hash);
        }

        await using var connection = await dataSource.OpenConnectionAsync();
        await Assert
            .That(
                await Databases.Scalar<string?>(
                    connection,
                    "SELECT nullif(current_setting('kungfood.access_token_hash', true), '')"
                )
            )
            .IsNull();
        await Assert
            .That(await Databases.Scalar<long>(connection, "SELECT count(*) FROM \"AccessTokens\""))
            .IsEqualTo(0L);
    }

    [Test]
    public async Task Everything_the_tools_read_for_household_A_holds_nothing_of_household_B()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var plans = scope.ServiceProvider.GetRequiredService<IWeekPlanRepository>();
        var shopping = scope.ServiceProvider.GetRequiredService<IShoppingListRepository>();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var hash = AccessTokenRules.HashOf(AccessTokenRules.NewSecret())!;
        await tokens.AddAsync(
            seeded.HouseholdA,
            Token(seeded.HouseholdA, seeded.AccountA),
            hash,
            10
        );
        var theirs = Recipe("Their secret stew");
        await recipes.AddAsync(seeded.HouseholdB, theirs, seeded.AccountB);
        await plans.UpdateAsync(seeded.HouseholdB, Monday, plan =>
            WeekPlanRules.Add(
                plan,
                new PlannedMeal(
                    Guid.NewGuid(),
                    Monday,
                    0,
                    PlannedMealKind.EatingOut,
                    null,
                    null,
                    Rational.One,
                    [seeded.EaterB],
                    "theirs"
                )
            )
        );
        await shopping.UpdateAsync(seeded.HouseholdB, list =>
            ShoppingListRules.Add(
                list,
                [
                    new ShoppingEntry(
                        "flour",
                        "Flour",
                        new ShoppingContribution(
                            Guid.NewGuid(),
                            Guid.NewGuid(),
                            "Their bread",
                            "200 g flour",
                            Quantity.Exact(new Rational(200), Unit.Gram),
                            Rational.One
                        )
                    ),
                ],
                Made
            )
        );

        var owner = (await tokens.FindAsync(hash))!;

        await Assert.That(owner.HouseholdId).IsEqualTo(seeded.HouseholdA);
        await Assert.That(await recipes.ListAsync(owner.HouseholdId)).IsEmpty();
        await Assert.That(await recipes.SearchAsync(owner.HouseholdId, "stew", 10)).IsEmpty();
        await Assert.That(await recipes.FindAsync(owner.HouseholdId, theirs.Id)).IsNull();
        await Assert.That((await plans.GetAsync(owner.HouseholdId, Monday)).Meals).IsEmpty();
        await Assert.That((await shopping.GetAsync(owner.HouseholdId)).Items).IsEmpty();
    }

    private static AccessToken Token(Guid household, Guid account) =>
        new(Guid.CreateVersion7(), account, household, "Laptop", Made, null);

    private static Recipe Recipe(string title) =>
        new(
            Guid.NewGuid(),
            title,
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [new IngredientLine(Guid.NewGuid(), "1 onion", null, "onion", null)]
                ),
            ],
            [],
            Made,
            Made,
            1
        );
}
