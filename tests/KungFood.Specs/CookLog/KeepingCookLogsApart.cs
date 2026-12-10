using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.CookLog.CookLogScenes;

namespace KungFood.Specs.CookLog;

public class KeepingCookLogsApart
{
    [Test]
    public async Task Another_household_neither_reads_records_changes_nor_deletes_in_a_cook_log()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var chili = await MakeRecipe(system, sam, "Chili");
        var entry = await Recorded(
            system,
            sam,
            chili,
            Draft(note: "Ours", verdicts: [Says(sam.AccountId, Verdict.Loved)])
        );

        var read = await system.Send<Result<IReadOnlyList<CookLogEntry>>>(
            new ListCookLog(alex.Caller, chili.Id)
        );
        var recorded = await Record(system, alex, chili, Draft());
        var changed = await system.Send<Result<CookLogEntry>>(
            new ChangeCookLogEntry(alex.Caller, chili.Id, entry.Id, Draft(note: "Theirs"))
        );
        var deleted = await system.Send<Result>(
            new DeleteCookLogEntry(alex.Caller, chili.Id, entry.Id)
        );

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
        var kept = await Entries(system, sam, chili);
        await Assert.That(kept.Single().Note).IsEqualTo("Ours");
        await Assert.That((await SummaryOf(system, sam, chili))!.TimesCooked).IsEqualTo(1);
    }

    [Test]
    public async Task One_household_s_cooking_does_not_show_in_another_s_recipes_or_list()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var ours = await MakeRecipe(system, sam, "Chili");
        var theirs = await MakeRecipe(system, alex, "Chili");
        await Recorded(system, sam, ours, Draft());

        var alexList = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(alex.Caller))
        ).Value;

        await Assert.That(await SummaryOf(system, alex, theirs)).IsNull();
        await Assert.That(alexList.Single().LastCookedOn).IsNull();
        await Assert.That(await Entries(system, alex, theirs)).IsEmpty();
    }

    [Test]
    public async Task An_eater_of_another_household_cannot_be_given_a_verdict()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var chili = await MakeRecipe(system, sam, "Chili");

        var recorded = await Record(
            system,
            sam,
            chili,
            Draft(verdicts: [Says(alex.AccountId, Verdict.Loved)])
        );

        await Assert
            .That(recorded.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.UnknownEater);
    }
}
