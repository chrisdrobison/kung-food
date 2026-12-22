using KungFood.Domain.CookbookActivity;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class CookbookActivityKeptApart
{
    private static readonly DateTimeOffset At = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private sealed class SeededCookbook(
        ServiceProvider services,
        AsyncServiceScope scope,
        TwoHouseholds seeded,
        Guid cookbook,
        Guid recipe
    ) : IAsyncDisposable
    {
        public TwoHouseholds Seeded => seeded;

        public Guid Cookbook => cookbook;

        public Guid Recipe => recipe;

        public IServiceProvider Provider => scope.ServiceProvider;

        public T Get<T>()
            where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await services.DisposeAsync();
        }
    }

    private async Task<SeededCookbook> SetUpAsync()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        var services = await ApplicationHost.Build(System);
        var scope = services.CreateAsyncScope();
        var recipe = Guid.NewGuid();
        await scope
            .ServiceProvider.GetRequiredService<IRecipeRepository>()
            .AddAsync(seeded.HouseholdA, ContractRecipes.CreateSoup(recipe), seeded.AccountA);
        var cookbook = new Cookbook(Guid.NewGuid(), "Weeknights", null, At, At, []);
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        await cookbooks.AddAsync(seeded.HouseholdA, cookbook);
        await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, recipe, At, seeded.AccountA);
        return new SeededCookbook(services, scope, seeded, cookbook.Id, recipe);
    }

    [Test]
    public async Task What_happened_in_a_cookbook_is_seen_by_the_household_that_has_it_and_by_no_other_household()
    {
        var set = await SetUpAsync();
        await using var _held = set;
        var (seeded, cookbook, recipe) = (set.Seeded, set.Cookbook, set.Recipe);
        var activity = set.Get<ICookbookActivityRepository>();

        var own = await activity.ListHappeningsAsync(seeded.HouseholdA, cookbook, null);
        var other = await activity.ListHappeningsAsync(seeded.HouseholdB, cookbook, null);

        var added = own.Single();
        await Assert.That(added.Kind).IsEqualTo(CookbookActivityKind.Added);
        await Assert.That(added.RecipeId).IsEqualTo(recipe);
        await Assert.That(added.AccountId).IsEqualTo(seeded.AccountA);
        await Assert.That(added.HouseholdId).IsEqualTo(seeded.HouseholdA);
        await Assert.That(added.At).IsEqualTo(At);
        await Assert.That(other).IsEmpty();
    }

    [Test]
    public async Task A_recipe_put_back_in_a_new_order_keeps_who_added_it_and_when()
    {
        var set = await SetUpAsync();
        await using var _held = set;
        var (seeded, cookbook, recipe) = (set.Seeded, set.Cookbook, set.Recipe);
        var recipes = set.Get<IRecipeRepository>();
        var cookbooks = set.Get<ICookbookRepository>();
        var activity = set.Get<ICookbookActivityRepository>();
        var second = Guid.NewGuid();
        await recipes.AddAsync(
            seeded.HouseholdA,
            ContractRecipes.CreateSoup(second),
            seeded.AccountA
        );
        await cookbooks.AddRecipeAsync(
            seeded.HouseholdA,
            cookbook,
            second,
            At.AddMinutes(1),
            seeded.AccountA
        );
        await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook, Guid.NewGuid(), At);

        await cookbooks.SetOrderAsync(
            seeded.HouseholdA,
            cookbook,
            [second, recipe],
            [],
            At.AddMinutes(2)
        );

        var times = (await activity.ListHappeningsAsync(seeded.HouseholdA, cookbook, null))
            .Select(h => (h.RecipeId, h.At))
            .ToList();
        await Assert.That(times).IsEquivalentTo([(recipe, At), (second, At.AddMinutes(1))]);
    }

    [Test]
    public async Task What_a_person_has_seen_is_kept_for_them_in_their_household_only()
    {
        var set = await SetUpAsync();
        await using var _held = set;
        var (seeded, cookbook) = (set.Seeded, set.Cookbook);
        var activity = set.Get<ICookbookActivityRepository>();

        await activity.MarkSeenAsync(
            seeded.HouseholdB,
            seeded.AccountB,
            seeded.HouseholdA,
            cookbook,
            At.AddHours(2)
        );

        var seen = await activity.ListSeenTimesAsync(
            seeded.HouseholdB,
            seeded.AccountB,
            [cookbook]
        );
        await Assert.That(seen[cookbook]).IsEqualTo(At.AddHours(2));
        await Assert
            .That(await activity.ListSeenTimesAsync(seeded.HouseholdA, seeded.AccountB, [cookbook]))
            .IsEmpty();
        await Assert
            .That(await activity.ListSeenTimesAsync(seeded.HouseholdB, seeded.AccountA, [cookbook]))
            .IsEmpty();
    }

    [Test]
    public async Task Two_marks_at_once_both_succeed_and_the_later_time_is_kept()
    {
        var set = await SetUpAsync();
        await using var _held = set;
        var (seeded, cookbook) = (set.Seeded, set.Cookbook);
        var services = set.Provider;

        async Task Mark(DateTimeOffset through)
        {
            await using var own = services.CreateAsyncScope();
            await own
                .ServiceProvider.GetRequiredService<ICookbookActivityRepository>()
                .MarkSeenAsync(
                    seeded.HouseholdB,
                    seeded.AccountB,
                    seeded.HouseholdA,
                    cookbook,
                    through
                );
        }

        await Task.WhenAll(Enumerable.Range(1, 8).Select(i => Mark(At.AddMinutes(i))));

        var seen = await set.Get<ICookbookActivityRepository>()
            .ListSeenTimesAsync(seeded.HouseholdB, seeded.AccountB, [cookbook]);
        await Assert.That(seen[cookbook]).IsEqualTo(At.AddMinutes(8));
    }

    [Test]
    public async Task A_mark_for_a_cookbook_that_is_not_there_keeps_nothing()
    {
        var set = await SetUpAsync();
        await using var _held = set;
        var seeded = set.Seeded;
        var activity = set.Get<ICookbookActivityRepository>();
        var missing = Guid.NewGuid();

        await activity.MarkSeenAsync(
            seeded.HouseholdB,
            seeded.AccountB,
            seeded.HouseholdA,
            missing,
            At
        );

        await Assert
            .That(await activity.ListSeenTimesAsync(seeded.HouseholdB, seeded.AccountB, [missing]))
            .IsEmpty();
    }

    [Test]
    public async Task The_cookbooks_another_household_has_accepted_are_listed_for_the_owner_only()
    {
        var set = await SetUpAsync();
        await using var _held = set;
        var (seeded, cookbook) = (set.Seeded, set.Cookbook);
        var shares = set.Get<ICookbookShareRepository>();
        var issued = CookbookShareRules.Issue(Guid.NewGuid(), cookbook, seeded.AccountA, At);
        var hash = CookbookShareRules.HashToken(issued.Token)!;
        await shares.AddAsync(seeded.HouseholdA, issued.Share, hash);

        await Assert.That(await shares.ListAcceptedCookbookIdsAsync(seeded.HouseholdA)).IsEmpty();

        await shares.AcceptAsync(seeded.HouseholdB, seeded.AccountB, hash, At);

        await Assert
            .That(await shares.ListAcceptedCookbookIdsAsync(seeded.HouseholdA))
            .IsEquivalentTo([cookbook]);
        await Assert.That(await shares.ListAcceptedCookbookIdsAsync(seeded.HouseholdB)).IsEmpty();
        await Assert
            .That((await shares.FindAccessAsync(seeded.HouseholdB, cookbook))!.AcceptedAt)
            .IsEqualTo(At);
    }
}
