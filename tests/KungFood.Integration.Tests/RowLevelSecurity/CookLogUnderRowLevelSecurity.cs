using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class CookLogUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task An_entry_comes_back_with_its_date_scale_and_verdicts_and_can_be_replaced_and_removed()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var log = scope.ServiceProvider.GetRequiredService<ICookLogRepository>();
        var recipe = Soup("Soup");
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var robin = Guid.NewGuid();
        var entry = Entry(
            recipe.Id,
            new DateOnly(2026, 12, 8),
            new Rational(3, 2),
            seeded.AccountA,
            new EaterVerdict(robin, "Robin", Verdict.Loved, "Seconds, please")
        );

        await log.AddAsync(seeded.HouseholdA, entry);

        var read = await log.FindAsync(seeded.HouseholdA, recipe.Id, entry.Id);
        await Assert.That(read!.CookedOn).IsEqualTo(new DateOnly(2026, 12, 8));
        await Assert.That(read.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(read.RecordedBy).IsEqualTo(seeded.AccountA);
        await Assert.That(read.Verdicts.Single().EaterName).IsEqualTo("Robin");
        await Assert.That(read.Verdicts.Single().Verdict).IsEqualTo(Verdict.Loved);
        await Assert.That(read.Verdicts.Single().Note).IsEqualTo("Seconds, please");

        var changed = entry with
        {
            CookedOn = new DateOnly(2026, 12, 7),
            Verdicts = [new EaterVerdict(robin, "Robin", Verdict.Refused, null)],
        };
        await Assert.That(await log.ReplaceAsync(seeded.HouseholdA, changed)).IsTrue();

        var after = await log.FindAsync(seeded.HouseholdA, recipe.Id, entry.Id);
        await Assert.That(after!.CookedOn).IsEqualTo(new DateOnly(2026, 12, 7));
        await Assert.That(after.Verdicts.Single().Verdict).IsEqualTo(Verdict.Refused);
        await Assert.That(after.Verdicts.Single().Note).IsNull();
        var last = await log.ListLastCookedAsync(seeded.HouseholdA);
        await Assert.That(last.Single().LastCookedOn).IsEqualTo(new DateOnly(2026, 12, 7));

        await Assert.That(await log.RemoveAsync(seeded.HouseholdA, recipe.Id, entry.Id)).IsTrue();
        await Assert.That(await log.ListAsync(seeded.HouseholdA, recipe.Id)).IsEmpty();
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"CookLogVerdicts\" WHERE \"EntryId\" = @id",
                    ("id", entry.Id)
                )
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_cannot_change_it()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var log = scope.ServiceProvider.GetRequiredService<ICookLogRepository>();
        var recipe = Soup("Soup");
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var entry = Entry(
            recipe.Id,
            new DateOnly(2026, 12, 8),
            1,
            seeded.AccountA,
            new EaterVerdict(Guid.NewGuid(), "Robin", Verdict.Liked, null)
        );
        await log.AddAsync(seeded.HouseholdA, entry);

        await log.AddAsync(seeded.HouseholdB, entry with { Id = Guid.NewGuid() });
        var replaced = await log.ReplaceAsync(seeded.HouseholdB, entry with { Note = "Stolen" });
        var removed = await log.RemoveAsync(seeded.HouseholdB, recipe.Id, entry.Id);

        await Assert.That(await log.ListAsync(seeded.HouseholdB, recipe.Id)).IsEmpty();
        await Assert.That(await log.FindAsync(seeded.HouseholdB, recipe.Id, entry.Id)).IsNull();
        await Assert.That(await log.ListLastCookedAsync(seeded.HouseholdB)).IsEmpty();
        await Assert.That(replaced).IsFalse();
        await Assert.That(removed).IsFalse();
        var kept = await log.ListAsync(seeded.HouseholdA, recipe.Id);
        await Assert.That(kept.Count).IsEqualTo(1);
        await Assert.That(kept.Single().Note).IsNull();
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(await Databases.Scalar<long>(app, "SELECT count(*) FROM \"CookLogEntries\""))
            .IsEqualTo(0L);
        await Assert
            .That(await Databases.Scalar<long>(app, "SELECT count(*) FROM \"CookLogVerdicts\""))
            .IsEqualTo(0L);
    }

    [Test]
    public async Task The_latest_verdict_of_each_eater_on_each_recipe_is_read_in_one_call_and_another_household_sees_none()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var log = scope.ServiceProvider.GetRequiredService<ICookLogRepository>();
        var (stew, soup) = (Soup("Stew"), Soup("Soup"));
        await recipes.AddAsync(seeded.HouseholdA, stew, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, soup, seeded.AccountA);
        var (robin, ada) = (Guid.NewGuid(), Guid.NewGuid());
        await log.AddAsync(
            seeded.HouseholdA,
            Entry(
                stew.Id,
                new DateOnly(2026, 11, 1),
                1,
                seeded.AccountA,
                new EaterVerdict(robin, "Robin", Verdict.Loved, null),
                new EaterVerdict(ada, "Ada", Verdict.Refused, null)
            )
        );
        await log.AddAsync(
            seeded.HouseholdA,
            Entry(
                stew.Id,
                new DateOnly(2026, 12, 3),
                1,
                seeded.AccountA,
                new EaterVerdict(robin, "Robin", Verdict.Tolerated, null)
            )
        );
        await log.AddAsync(
            seeded.HouseholdA,
            Entry(
                stew.Id,
                new DateOnly(2026, 11, 20),
                1,
                seeded.AccountA,
                new EaterVerdict(robin, "Robin", Verdict.Liked, null)
            )
        );
        await log.AddAsync(
            seeded.HouseholdA,
            Entry(
                soup.Id,
                new DateOnly(2026, 12, 5),
                1,
                seeded.AccountA,
                new EaterVerdict(robin, "Robin", Verdict.Refused, null)
            )
        );

        var latest = await log.ListLatestVerdictsAsync(seeded.HouseholdA);

        await Assert
            .That(latest.Select(v => (v.RecipeId, v.EaterId, v.Verdict, v.CookedOn)))
            .IsEquivalentTo([
                (stew.Id, robin, Verdict.Tolerated, new DateOnly(2026, 12, 3)),
                (stew.Id, ada, Verdict.Refused, new DateOnly(2026, 11, 1)),
                (soup.Id, robin, Verdict.Refused, new DateOnly(2026, 12, 5)),
            ]);
        await Assert.That(await log.ListLatestVerdictsAsync(seeded.HouseholdB)).IsEmpty();
    }

    [Test]
    public async Task Removing_a_recipe_removes_its_entries_and_verdicts_and_leaves_other_recipes_alone()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var log = scope.ServiceProvider.GetRequiredService<ICookLogRepository>();
        var (gone, kept) = (Soup("Gone"), Soup("Kept"));
        await recipes.AddAsync(seeded.HouseholdA, gone, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, kept, seeded.AccountA);
        var verdict = new EaterVerdict(Guid.NewGuid(), "Robin", Verdict.Tolerated, null);
        var goneEntry = Entry(gone.Id, new DateOnly(2026, 12, 1), 1, seeded.AccountA, verdict);
        var keptEntry = Entry(kept.Id, new DateOnly(2026, 12, 2), 1, seeded.AccountA, verdict);
        await log.AddAsync(seeded.HouseholdA, goneEntry);
        await log.AddAsync(seeded.HouseholdA, keptEntry);

        await recipes.RemoveAsync(seeded.HouseholdA, gone.Id);

        await Assert.That(await log.ListAsync(seeded.HouseholdA, gone.Id)).IsEmpty();
        await Assert.That((await log.ListAsync(seeded.HouseholdA, kept.Id)).Count).IsEqualTo(1);
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"CookLogEntries\" WHERE \"RecipeId\" = @id",
                    ("id", gone.Id)
                )
            )
            .IsEqualTo(0L);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"CookLogVerdicts\" WHERE \"EntryId\" = @id",
                    ("id", goneEntry.Id)
                )
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task An_entry_for_a_recipe_the_household_does_not_have_is_not_kept()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var log = scope.ServiceProvider.GetRequiredService<ICookLogRepository>();
        var recipe = Soup("Soup");
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        await log.AddAsync(
            seeded.HouseholdB,
            Entry(recipe.Id, new DateOnly(2026, 12, 8), 1, seeded.AccountB)
        );

        await Assert.That(await log.ListAsync(seeded.HouseholdA, recipe.Id)).IsEmpty();
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"CookLogEntries\" WHERE \"RecipeId\" = @recipe",
                    ("recipe", recipe.Id)
                )
            )
            .IsEqualTo(0L);
    }

    private static CookLogEntry Entry(
        Guid recipeId,
        DateOnly cookedOn,
        Rational scale,
        Guid recordedBy,
        params EaterVerdict[] verdicts
    ) => new(Guid.NewGuid(), recipeId, cookedOn, scale, null, recordedBy, Saved, verdicts);

    private static Recipe Soup(string title)
    {
        var line = new IngredientLine(Guid.NewGuid(), "water", null, "water", null);
        return new Recipe(
            Guid.NewGuid(),
            title,
            [new IngredientGroup(Guid.NewGuid(), null, [line])],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [new Step(Guid.NewGuid(), "Boil the water.", [])]
                ),
            ],
            Saved,
            Saved,
            1
        );
    }
}
