using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;

namespace KungFood.Integration.Tests.CookLog;

public class ReadingTheCookLog
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Two_entries_make_the_recipe_show_its_last_cooked_date_the_count_and_each_eaters_latest_verdict_and_the_entries_are_listed_newest_first()
    {
        var sam = await App.CreateHouseholdAsync();
        var (samEater, robin) = (await App.AddEater(sam, "Sam"), await App.AddEater(sam, "Robin"));
        var chili = await App.MakeRecipe(sam, "Chili");
        var older = await App.RecordSuccessfullyAsync(
            sam,
            chili,
            CreateCookLogDraft(
                Today.AddDays(-10),
                verdicts:
                [
                    CreateVerdictDraft(samEater.Id, Verdict.Tolerated),
                    CreateVerdictDraft(robin.Id, Verdict.Loved),
                ]
            )
        );
        var newer = await App.RecordSuccessfullyAsync(
            sam,
            chili,
            CreateCookLogDraft(
                Today.AddDays(-2),
                verdicts: [CreateVerdictDraft(robin.Id, Verdict.Refused, "Changed his mind")]
            )
        );

        var summary = await App.GetCookLogSummaryAsync(sam, chili);

        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today.AddDays(-2));
        await Assert.That(summary.TimesCooked).IsEqualTo(2);
        await Assert
            .That(summary.Verdicts.Select(v => (v.EaterName, v.Verdict, v.CookedOn, v.Note)))
            .IsEquivalentTo(
                [
                    ("Robin", Verdict.Refused, Today.AddDays(-2), "Changed his mind"),
                    ("Sam", Verdict.Tolerated, Today.AddDays(-10), null),
                ],
                CollectionOrdering.Matching
            );
        await Assert
            .That((await App.ListCookLogAsync(sam, chili)).Select(e => e.Id))
            .IsEquivalentTo([newer.Id, older.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_recipe_list_gives_each_recipe_its_last_cooked_date_and_none_for_one_never_cooked()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var soup = await App.MakeRecipe(sam, "Soup");
        await App.RecordSuccessfullyAsync(sam, chili, CreateCookLogDraft(Today.AddDays(-8)));
        await App.RecordSuccessfullyAsync(sam, chili, CreateCookLogDraft(Today.AddDays(-3)));

        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam))
        ).Value;
        var searched = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam, "Chili"))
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
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        await App.RecordSuccessfullyAsync(sam, chili, CreateCookLogDraft());

        var updated = await App.Send<Result<Recipe>>(
            new UpdateRecipe(sam, chili.Id, chili.Version, "Better chili", [], [])
        );

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(updated.Value.CookLog!.TimesCooked).IsEqualTo(1);
        await Assert.That((await App.ListCookLogAsync(sam, chili)).Count).IsEqualTo(1);
    }
}
