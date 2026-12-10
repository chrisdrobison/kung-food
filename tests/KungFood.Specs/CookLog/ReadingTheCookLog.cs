using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.CookLog.CookLogScenes;

namespace KungFood.Specs.CookLog;

public class ReadingTheCookLog
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    [Test]
    public async Task Two_entries_on_different_days_make_the_newer_the_last_cooked_the_count_two_and_the_latest_verdicts()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var robin = await AddEater(system, sam, "Robin");
        var chili = await MakeRecipe(system, sam, "Chili");
        await Recorded(
            system,
            sam,
            chili,
            Draft(
                Today.AddDays(-10),
                verdicts: [Says(sam.AccountId, Verdict.Tolerated), Says(robin.Id, Verdict.Loved)]
            )
        );
        await Recorded(
            system,
            sam,
            chili,
            Draft(
                Today.AddDays(-2),
                verdicts: [Says(robin.Id, Verdict.Refused, "Changed his mind")]
            )
        );

        var summary = await SummaryOf(system, sam, chili);

        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today.AddDays(-2));
        await Assert.That(summary.TimesCooked).IsEqualTo(2);
        await Assert
            .That(summary.Verdicts.Select(v => (v.EaterName, v.Verdict, v.CookedOn)))
            .IsEquivalentTo([
                ("Robin", Verdict.Refused, Today.AddDays(-2)),
                ("Sam", Verdict.Tolerated, Today.AddDays(-10)),
            ]);
        await Assert
            .That(summary.Verdicts.Single(v => v.EaterName == "Robin").Note)
            .IsEqualTo("Changed his mind");
    }

    [Test]
    public async Task The_latest_verdict_is_by_date_cooked_not_by_the_order_recorded()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        await Recorded(
            system,
            sam,
            chili,
            Draft(Today.AddDays(-1), verdicts: [Says(sam.AccountId, Verdict.Loved)])
        );
        system.Fake<FakeClock>().Advance(TimeSpan.FromMinutes(5));
        await Recorded(
            system,
            sam,
            chili,
            Draft(Today.AddDays(-30), verdicts: [Says(sam.AccountId, Verdict.Refused)])
        );

        var summary = await SummaryOf(system, sam, chili);

        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today.AddDays(-1));
        await Assert.That(summary.Verdicts.Single().Verdict).IsEqualTo(Verdict.Loved);
    }

    [Test]
    public async Task On_one_day_the_verdict_recorded_later_is_the_latest()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        await Recorded(system, sam, chili, Draft(verdicts: [Says(sam.AccountId, Verdict.Liked)]));
        system.Fake<FakeClock>().Advance(TimeSpan.FromHours(2));
        await Recorded(system, sam, chili, Draft(verdicts: [Says(sam.AccountId, Verdict.Refused)]));

        var summary = await SummaryOf(system, sam, chili);

        await Assert.That(summary!.Verdicts.Single().Verdict).IsEqualTo(Verdict.Refused);
    }

    [Test]
    public async Task An_eater_with_no_verdict_on_the_newest_entry_keeps_the_one_before()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var robin = await AddEater(system, sam, "Robin");
        var chili = await MakeRecipe(system, sam, "Chili");
        await Recorded(
            system,
            sam,
            chili,
            Draft(Today.AddDays(-5), verdicts: [Says(robin.Id, Verdict.Liked)])
        );
        await Recorded(system, sam, chili, Draft(Today));

        var summary = await SummaryOf(system, sam, chili);

        await Assert.That(summary!.TimesCooked).IsEqualTo(2);
        await Assert.That(summary.Verdicts.Single().Verdict).IsEqualTo(Verdict.Liked);
    }

    [Test]
    public async Task The_entries_are_listed_newest_first()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var older = await Recorded(system, sam, chili, Draft(Today.AddDays(-9)));
        var newest = await Recorded(system, sam, chili, Draft(Today));
        var middle = await Recorded(system, sam, chili, Draft(Today.AddDays(-3)));

        var listed = await Entries(system, sam, chili);

        await Assert
            .That(listed.Select(e => e.Id).SequenceEqual([newest.Id, middle.Id, older.Id]))
            .IsTrue();
    }

    [Test]
    public async Task The_recipe_list_gives_each_recipe_its_last_cooked_date_and_none_for_one_never_cooked()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");
        await Recorded(system, sam, chili, Draft(Today.AddDays(-8)));
        await Recorded(system, sam, chili, Draft(Today.AddDays(-3)));

        var listed = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam.Caller))
        ).Value;
        var searched = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(sam.Caller, "Chili")
            )
        ).Value;

        await Assert
            .That(listed.Single(r => r.Id == chili.Id).LastCookedOn)
            .IsEqualTo(Today.AddDays(-3));
        await Assert.That(listed.Single(r => r.Id == soup.Id).LastCookedOn).IsNull();
        await Assert.That(searched.Single().LastCookedOn).IsEqualTo(Today.AddDays(-3));
    }

    [Test]
    public async Task Saving_the_recipe_again_keeps_its_cook_log_and_shows_it_in_the_saved_recipe()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        await Recorded(system, sam, chili, Draft());

        var updated = await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, chili.Id, chili.Version, "Better chili", [], [])
        );

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(updated.Value.CookLog!.TimesCooked).IsEqualTo(1);
        await Assert.That((await Entries(system, sam, chili)).Count).IsEqualTo(1);
    }
}
