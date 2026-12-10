using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Eaters;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.CookLog.CookLogScenes;

namespace KungFood.Specs.CookLog;

public class ChangingTheCookLog
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static Task<Result<CookLogEntry>> Change(
        SpecSystem system,
        SignedUpAccount who,
        CookLogEntry entry,
        CookLogDraft draft
    ) =>
        system.Send<Result<CookLogEntry>>(
            new ChangeCookLogEntry(who.Caller, entry.RecipeId, entry.Id, draft)
        );

    [Test]
    public async Task Changing_a_verdict_shows_in_the_recipe_and_keeps_who_recorded_it_and_when()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var entry = await Recorded(
            system,
            sam,
            chili,
            Draft(verdicts: [Says(sam.AccountId, Verdict.Loved)])
        );
        system.Fake<FakeClock>().Advance(TimeSpan.FromDays(1));

        var changed = await Change(
            system,
            sam,
            entry,
            Draft(Today.AddDays(-1), "Meh", 3, 2, Says(sam.AccountId, Verdict.Refused))
        );

        await Assert.That(changed.IsSuccess).IsTrue();
        await Assert.That(changed.Value.Id).IsEqualTo(entry.Id);
        await Assert.That(changed.Value.RecordedAt).IsEqualTo(entry.RecordedAt);
        await Assert.That(changed.Value.RecordedBy).IsEqualTo(entry.RecordedBy);
        await Assert.That(changed.Value.Scale).IsEqualTo(new Rational(3, 2));
        var summary = await SummaryOf(system, sam, chili);
        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today.AddDays(-1));
        await Assert.That(summary.TimesCooked).IsEqualTo(1);
        await Assert.That(summary.Verdicts.Single().Verdict).IsEqualTo(Verdict.Refused);
        await Assert.That((await Entries(system, sam, chili)).Single().Note).IsEqualTo("Meh");
    }

    [Test]
    public async Task A_verdict_left_out_of_a_change_is_removed()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var entry = await Recorded(
            system,
            sam,
            chili,
            Draft(verdicts: [Says(sam.AccountId, Verdict.Loved)])
        );

        await Change(system, sam, entry, Draft());

        await Assert.That((await SummaryOf(system, sam, chili))!.Verdicts).IsEmpty();
    }

    [Test]
    public async Task A_change_that_breaks_a_rule_is_refused_and_leaves_the_entry_as_it_was()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var entry = await Recorded(system, sam, chili, Draft(note: "Good"));

        var future = await Change(system, sam, entry, Draft(Today.AddDays(5)));

        await Assert.That(future.HasError<CookLogDateInvalid>()).IsTrue();
        await Assert.That((await Entries(system, sam, chili)).Single().Note).IsEqualTo("Good");
    }

    [Test]
    public async Task Deleting_an_entry_shows_in_the_recipe()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var older = await Recorded(system, sam, chili, Draft(Today.AddDays(-4)));
        var newer = await Recorded(system, sam, chili, Draft(Today));

        var deleted = await system.Send<Result>(
            new DeleteCookLogEntry(sam.Caller, chili.Id, newer.Id)
        );

        await Assert.That(deleted.IsSuccess).IsTrue();
        var summary = await SummaryOf(system, sam, chili);
        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today.AddDays(-4));
        await Assert.That(summary.TimesCooked).IsEqualTo(1);
        var again = await system.Send<Result>(
            new DeleteCookLogEntry(sam.Caller, chili.Id, newer.Id)
        );
        await Assert.That(again.HasError<NoSuchCookLogEntry>()).IsTrue();
        await system.Send<Result>(new DeleteCookLogEntry(sam.Caller, chili.Id, older.Id));
        await Assert.That(await SummaryOf(system, sam, chili)).IsNull();
    }

    [Test]
    public async Task An_entry_cannot_be_changed_or_deleted_through_another_recipe()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");
        var entry = await Recorded(system, sam, chili, Draft());

        var changed = await system.Send<Result<CookLogEntry>>(
            new ChangeCookLogEntry(sam.Caller, soup.Id, entry.Id, Draft(note: "x"))
        );
        var deleted = await system.Send<Result>(
            new DeleteCookLogEntry(sam.Caller, soup.Id, entry.Id)
        );

        await Assert.That(changed.HasError<NoSuchCookLogEntry>()).IsTrue();
        await Assert.That(deleted.HasError<NoSuchCookLogEntry>()).IsTrue();
        await Assert.That((await Entries(system, sam, chili)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_eater_who_is_removed_keeps_the_verdicts_already_given_with_the_name_they_had()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var robin = await AddEater(system, sam, "Robin");
        var chili = await MakeRecipe(system, sam, "Chili");
        var entry = await Recorded(
            system,
            sam,
            chili,
            Draft(verdicts: [Says(robin.Id, Verdict.Loved), Says(sam.AccountId, Verdict.Liked)])
        );

        await system.Send<Result>(new RemoveEater(sam.Caller, robin.Id));

        var summary = await SummaryOf(system, sam, chili);
        await Assert
            .That(summary!.Verdicts.Select(v => v.EaterName))
            .IsEquivalentTo(["Robin", "Sam"]);
        var kept = await Change(
            system,
            sam,
            entry,
            Draft(
                note: "Edited",
                verdicts: [Says(robin.Id, Verdict.Loved), Says(sam.AccountId, Verdict.Liked)]
            )
        );
        await Assert.That(kept.IsSuccess).IsTrue();
        await Assert
            .That(kept.Value.Verdicts.Select(v => v.EaterName))
            .IsEquivalentTo(["Robin", "Sam"]);
        var added = await Record(
            system,
            sam,
            chili,
            Draft(verdicts: [Says(robin.Id, Verdict.Loved)])
        );
        await Assert
            .That(added.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.UnknownEater);
    }

    [Test]
    public async Task Deleting_a_recipe_deletes_its_entries()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        var entry = await Recorded(system, sam, chili, Draft());

        await system.Send<Result>(new DeleteRecipe(sam.Caller, chili.Id));

        var listed = await system.Send<Result<IReadOnlyList<CookLogEntry>>>(
            new ListCookLog(sam.Caller, chili.Id)
        );
        await Assert.That(listed.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That(
                await system
                    .Fake<KungFood.Testing.InMemoryCookLogRepository>()
                    .FindAsync(sam.Caller.HouseholdId, chili.Id, entry.Id)
            )
            .IsNull();
    }
}
