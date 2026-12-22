using System.Text;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class AccessTokensKeptApart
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
        var hash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var token = CreateAccessToken(seeded.HouseholdA, seeded.AccountA);
        await tokens.AddAsync(seeded.HouseholdA, token, hash, AccessTokenRules.MaxPerMember);

        var owner = await tokens.FindOwnerBySecretHashAsync(hash);
        var theirs = await tokens.ListAsync(seeded.HouseholdB, seeded.AccountA);
        var revoked = await tokens.RevokeAsync(seeded.HouseholdB, seeded.AccountA, token.Id);
        var unknown = await tokens.FindOwnerBySecretHashAsync(
            AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!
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
        var shopperHash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var readerHash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var shopper = CreateAccessToken(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenPermissions.ChangeShoppingList,
        };
        var reader = CreateAccessToken(seeded.HouseholdA, seeded.AccountA);
        await tokens.AddAsync(seeded.HouseholdA, shopper, shopperHash, 10);
        await tokens.AddAsync(seeded.HouseholdA, reader, readerHash, 10);

        var foundShopper = await tokens.FindOwnerBySecretHashAsync(shopperHash);
        var foundReader = await tokens.FindOwnerBySecretHashAsync(readerHash);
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
        var plannerHash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var bothHash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var planner = CreateAccessToken(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenPermissions.ChangeWeekPlan,
        };
        var both = CreateAccessToken(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions =
                AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan,
        };
        await tokens.AddAsync(seeded.HouseholdA, planner, plannerHash, 10);
        await tokens.AddAsync(seeded.HouseholdA, both, bothHash, 10);

        var foundPlanner = await tokens.FindOwnerBySecretHashAsync(plannerHash);
        var foundBoth = await tokens.FindOwnerBySecretHashAsync(bothHash);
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
        var writerHash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var allHash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var writer = CreateAccessToken(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenPermissions.ChangeRecipes,
        };
        var all = CreateAccessToken(seeded.HouseholdA, seeded.AccountA) with
        {
            Permissions = AccessTokenRules.AllPermissions,
        };
        await tokens.AddAsync(seeded.HouseholdA, writer, writerHash, 10);
        await tokens.AddAsync(seeded.HouseholdA, all, allHash, 10);

        var foundWriter = await tokens.FindOwnerBySecretHashAsync(writerHash);
        var foundAll = await tokens.FindOwnerBySecretHashAsync(allHash);
        var listed = await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA);

        await Assert.That((int)foundWriter!.Permissions).IsEqualTo(4);
        await Assert.That(foundWriter.Name).IsEqualTo(writer.Name);
        await Assert.That((int)foundAll!.Permissions).IsEqualTo(15);
        await Assert.That((int)listed.Single(t => t.Id == writer.Id).Permissions).IsEqualTo(4);
        await Assert.That((int)listed.Single(t => t.Id == all.Id).Permissions).IsEqualTo(15);
    }

    [Test]
    public async Task A_token_row_inserted_without_a_permission_as_every_token_before_this_column_is_read_only()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var hash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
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

        var found = await tokens.FindOwnerBySecretHashAsync(hash);

        await Assert.That(found!.Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
    }

    [Test]
    public async Task A_revoked_token_is_found_no_more_and_a_member_sees_only_their_own_tokens()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenRepository>();
        var hash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        var token = CreateAccessToken(seeded.HouseholdA, seeded.AccountA);
        await tokens.AddAsync(seeded.HouseholdA, token, hash, AccessTokenRules.MaxPerMember);

        var otherMember = await tokens.ListAsync(seeded.HouseholdA, seeded.AccountB);
        var stolen = await tokens.RevokeAsync(seeded.HouseholdA, seeded.AccountB, token.Id);
        var revoked = await tokens.RevokeAsync(seeded.HouseholdA, seeded.AccountA, token.Id);

        await Assert.That(otherMember).IsEmpty();
        await Assert.That(stolen).IsFalse();
        await Assert.That(revoked).IsTrue();
        await Assert.That(await tokens.FindOwnerBySecretHashAsync(hash)).IsNull();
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
                CreateAccessToken(seeded.HouseholdA, seeded.AccountA),
                AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!,
                3
            );
        var fourth = await tokens.AddAsync(
            seeded.HouseholdA,
            CreateAccessToken(seeded.HouseholdA, seeded.AccountA),
            AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!,
            3
        );
        var first = (await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA)).First();

        await tokens.RecordUseAsync(seeded.HouseholdA, first.Id, Made, TimeSpan.FromMinutes(1));
        await tokens.RecordUseAsync(
            seeded.HouseholdA,
            first.Id,
            Made.AddSeconds(30),
            TimeSpan.FromMinutes(1)
        );
        var once = (await tokens.ListAsync(seeded.HouseholdA, seeded.AccountA)).Single(t =>
            t.Id == first.Id
        );
        await tokens.RecordUseAsync(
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
        var secret = AccessTokenRules.GenerateSecret();
        var hash = AccessTokenRules.HashSecret(secret)!;
        await tokens.AddAsync(
            seeded.HouseholdA,
            CreateAccessToken(seeded.HouseholdA, seeded.AccountA),
            hash,
            10
        );

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        var stored = await Databases.QueryScalarAsync<byte[]>(
            admin,
            "SELECT \"SecretHash\" FROM \"AccessTokens\" WHERE \"HouseholdId\" = @household",
            ("household", seeded.HouseholdA)
        );
        var columns = await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'AccessTokens'"
        );

        await Assert.That(stored).IsEquivalentTo(hash);
        await Assert.That(stored.Length).IsEqualTo(32);
        await Assert.That(columns).IsEqualTo(9L);
        await Assert.That(stored).IsNotEquivalentTo(Encoding.ASCII.GetBytes(secret));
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
        var hash = AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!;
        await tokens.AddAsync(
            seeded.HouseholdA,
            CreateAccessToken(seeded.HouseholdA, seeded.AccountA),
            hash,
            10
        );
        var theirs = CreateRecipe("Their secret stew");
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

        var owner = (await tokens.FindOwnerBySecretHashAsync(hash))!;

        await Assert.That(owner.HouseholdId).IsEqualTo(seeded.HouseholdA);
        await Assert.That(await recipes.ListAsync(owner.HouseholdId)).IsEmpty();
        await Assert.That(await recipes.SearchAsync(owner.HouseholdId, "stew", 10)).IsEmpty();
        await Assert.That(await recipes.FindAsync(owner.HouseholdId, theirs.Id)).IsNull();
        await Assert.That((await plans.GetAsync(owner.HouseholdId, Monday)).Meals).IsEmpty();
        await Assert.That((await shopping.GetAsync(owner.HouseholdId)).Items).IsEmpty();
    }

    private static AccessToken CreateAccessToken(Guid household, Guid account) =>
        new(Guid.CreateVersion7(), account, household, "Laptop", Made, null);

    private static Recipe CreateRecipe(string title) =>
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
