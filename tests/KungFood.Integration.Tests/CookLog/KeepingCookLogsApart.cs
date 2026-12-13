using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;

namespace KungFood.Integration.Tests.CookLog;

public class KeepingCookLogsApart
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Another_household_neither_reads_records_changes_nor_deletes_in_a_cook_log()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var eater = await App.AddEater(sam, "Sam");
        var chili = await App.MakeRecipe(sam, "Chili");
        var entry = await App.Recorded(
            sam,
            chili,
            Draft(note: "Ours", verdicts: [Says(eater.Id, Verdict.Loved)])
        );

        var read = await App.Send<Result<IReadOnlyList<CookLogEntry>>>(
            new ListCookLog(alex, chili.Id)
        );
        var recorded = await App.Record(alex, chili, Draft());
        var changed = await App.Send<Result<CookLogEntry>>(
            new ChangeCookLogEntry(alex, chili.Id, entry.Id, Draft(note: "Theirs"))
        );
        var deleted = await App.Send<Result>(new DeleteCookLogEntry(alex, chili.Id, entry.Id));

        foreach (
            var refused in new[]
            {
                read.ToResult(),
                recorded.ToResult(),
                changed.ToResult(),
                deleted,
            }
        )
            await Assert.That(refused.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await App.Entries(sam, chili)).Single().Note).IsEqualTo("Ours");
        await Assert.That((await App.SummaryOf(sam, chili))!.TimesCooked).IsEqualTo(1);
    }

    [Test]
    public async Task One_household_s_cooking_does_not_show_in_another_s_recipes_or_list()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var ours = await App.MakeRecipe(sam, "Chili");
        var theirs = await App.MakeRecipe(alex, "Chili");
        await App.Recorded(sam, ours, Draft());

        var alexList = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(alex))
        ).Value;

        await Assert.That(await App.SummaryOf(alex, theirs)).IsNull();
        await Assert.That(alexList.Single().LastCookedOn).IsNull();
        await Assert.That(await App.Entries(alex, theirs)).IsEmpty();
    }

    [Test]
    public async Task An_eater_of_another_household_cannot_be_given_a_verdict()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var theirEater = await App.AddEater(alex, "Alex");
        var chili = await App.MakeRecipe(sam, "Chili");

        var recorded = await App.Record(
            sam,
            chili,
            Draft(verdicts: [Says(theirEater.Id, Verdict.Loved)])
        );

        await Assert
            .That(recorded.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.UnknownEater);
    }
}
