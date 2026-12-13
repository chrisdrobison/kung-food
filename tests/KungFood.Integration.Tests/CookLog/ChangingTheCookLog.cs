using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Eaters;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Repositories;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;

namespace KungFood.Integration.Tests.CookLog;

public class ChangingTheCookLog
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Changing_a_verdict_shows_in_the_recipe_and_keeps_who_recorded_it_and_when()
    {
        var sam = await App.NewHouseholdAsync();
        App.Clock.Set(Noon);
        var eater = await App.AddEater(sam, "Sam");
        var chili = await App.MakeRecipe(sam, "Chili");
        var entry = await App.Recorded(
            sam,
            chili,
            Draft(verdicts: [Says(eater.Id, Verdict.Loved)])
        );
        App.Clock.Advance(TimeSpan.FromDays(1));

        var changed = await App.Change(
            sam,
            entry,
            Draft(Today.AddDays(-1), "Meh", 3, 2, Says(eater.Id, Verdict.Refused))
        );

        await Assert.That(changed.IsSuccess).IsTrue();
        await Assert.That(changed.Value.Id).IsEqualTo(entry.Id);
        await Assert.That(changed.Value.RecordedAt).IsEqualTo(entry.RecordedAt);
        await Assert.That(changed.Value.RecordedBy).IsEqualTo(entry.RecordedBy);
        await Assert.That(changed.Value.Scale).IsEqualTo(new Rational(3, 2));
        var summary = await App.SummaryOf(sam, chili);
        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today.AddDays(-1));
        await Assert.That(summary.TimesCooked).IsEqualTo(1);
        await Assert.That(summary.Verdicts.Single().Verdict).IsEqualTo(Verdict.Refused);
        var kept = (await App.Entries(sam, chili)).Single();
        await Assert.That(kept.Note).IsEqualTo("Meh");
        await Assert.That(kept.Scale).IsEqualTo(new Rational(3, 2));
    }

    [Test]
    public async Task A_verdict_left_out_of_a_change_is_removed()
    {
        var sam = await App.NewHouseholdAsync();
        var eater = await App.AddEater(sam, "Sam");
        var chili = await App.MakeRecipe(sam, "Chili");
        var entry = await App.Recorded(
            sam,
            chili,
            Draft(verdicts: [Says(eater.Id, Verdict.Loved)])
        );

        await App.Change(sam, entry, Draft());

        await Assert.That((await App.SummaryOf(sam, chili))!.Verdicts).IsEmpty();
    }

    [Test]
    public async Task A_change_that_breaks_a_rule_is_refused_and_leaves_the_entry_as_it_was()
    {
        var sam = await App.NewHouseholdAsync();
        App.Clock.Set(Noon);
        var chili = await App.MakeRecipe(sam, "Chili");
        var entry = await App.Recorded(sam, chili, Draft(note: "Good"));

        var future = await App.Change(sam, entry, Draft(Today.AddDays(5)));

        await Assert.That(future.HasError<CookLogDateInvalid>()).IsTrue();
        await Assert.That((await App.Entries(sam, chili)).Single().Note).IsEqualTo("Good");
    }

    [Test]
    public async Task Deleting_an_entry_shows_in_the_recipe()
    {
        var sam = await App.NewHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var older = await App.Recorded(sam, chili, Draft(Today.AddDays(-4)));
        var newer = await App.Recorded(sam, chili, Draft(Today));

        var deleted = await App.Send<Result>(new DeleteCookLogEntry(sam, chili.Id, newer.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        var summary = await App.SummaryOf(sam, chili);
        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today.AddDays(-4));
        await Assert.That(summary.TimesCooked).IsEqualTo(1);
        var again = await App.Send<Result>(new DeleteCookLogEntry(sam, chili.Id, newer.Id));
        await Assert.That(again.HasError<NoSuchCookLogEntry>()).IsTrue();
        await App.Send<Result>(new DeleteCookLogEntry(sam, chili.Id, older.Id));
        await Assert.That(await App.SummaryOf(sam, chili)).IsNull();
    }

    [Test]
    public async Task An_entry_cannot_be_changed_or_deleted_through_another_recipe()
    {
        var sam = await App.NewHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var soup = await App.MakeRecipe(sam, "Soup");
        var entry = await App.Recorded(sam, chili, Draft());

        var changed = await App.Send<Result<CookLogEntry>>(
            new ChangeCookLogEntry(sam, soup.Id, entry.Id, Draft(note: "x"))
        );
        var deleted = await App.Send<Result>(new DeleteCookLogEntry(sam, soup.Id, entry.Id));

        await Assert.That(changed.HasError<NoSuchCookLogEntry>()).IsTrue();
        await Assert.That(deleted.HasError<NoSuchCookLogEntry>()).IsTrue();
        await Assert.That((await App.Entries(sam, chili)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_eater_who_is_removed_keeps_the_verdicts_already_given_with_the_name_they_had()
    {
        var sam = await App.NewHouseholdAsync();
        var (robin, other) = (await App.AddEater(sam, "Robin"), await App.AddEater(sam, "Sam"));
        var chili = await App.MakeRecipe(sam, "Chili");
        var entry = await App.Recorded(
            sam,
            chili,
            Draft(verdicts: [Says(robin.Id, Verdict.Loved), Says(other.Id, Verdict.Liked)])
        );

        await App.Send<Result>(new RemoveEater(sam, robin.Id));

        var summary = await App.SummaryOf(sam, chili);
        await Assert
            .That(summary!.Verdicts.Select(v => v.EaterName))
            .IsEquivalentTo(["Robin", "Sam"]);
        var kept = await App.Change(
            sam,
            entry,
            Draft(
                note: "Edited",
                verdicts: [Says(robin.Id, Verdict.Loved), Says(other.Id, Verdict.Liked)]
            )
        );
        await Assert.That(kept.IsSuccess).IsTrue();
        await Assert
            .That(kept.Value.Verdicts.Select(v => v.EaterName))
            .IsEquivalentTo(["Robin", "Sam"]);
        var added = await App.Record(sam, chili, Draft(verdicts: [Says(robin.Id, Verdict.Loved)]));
        await Assert
            .That(added.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.UnknownEater);
    }

    [Test]
    public async Task Deleting_a_recipe_deletes_its_entries()
    {
        var sam = await App.NewHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var entry = await App.Recorded(sam, chili, Draft());

        await App.Send<Result>(new DeleteRecipe(sam, chili.Id));

        var listed = await App.Send<Result<IReadOnlyList<CookLogEntry>>>(
            new ListCookLog(sam, chili.Id)
        );
        await Assert.That(listed.HasError<NoSuchRecipe>()).IsTrue();
        var stored = await App.Through<ICookLogRepository, CookLogEntry?>(log =>
            log.FindAsync(sam.HouseholdId, chili.Id, entry.Id)
        );
        await Assert.That(stored).IsNull();
    }
}
