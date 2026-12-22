using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;

namespace KungFood.Integration.Tests.CookLog;

public class RecordingACook
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_cook_with_two_eaters_is_recorded_and_the_recipe_shows_it()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var (samEater, robin) = (await App.AddEater(sam, "Sam"), await App.AddEater(sam, "Robin"));
        var chili = await App.MakeRecipe(sam, "Chili");

        var recorded = await App.Record(
            sam,
            chili,
            CreateCookLogDraft(
                note: "  Needed more salt ",
                verdicts:
                [
                    CreateVerdictDraft(samEater.Id, Verdict.Loved),
                    CreateVerdictDraft(robin.Id, Verdict.Refused, "Too spicy"),
                ]
            )
        );

        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(recorded.Value.CookedOn).IsEqualTo(Today);
        await Assert.That(recorded.Value.Scale).IsEqualTo(Rational.One);
        await Assert.That(recorded.Value.RecordedBy).IsEqualTo(sam.AccountId);
        await Assert.That(recorded.Value.RecordedAt).IsEqualTo(Noon);
        var summary = await App.GetCookLogSummaryAsync(sam, chili);
        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today);
        await Assert.That(summary.TimesCooked).IsEqualTo(1);
        await Assert
            .That(summary.Verdicts.Select(v => (v.EaterName, v.Verdict)))
            .IsEquivalentTo([("Robin", Verdict.Refused), ("Sam", Verdict.Loved)]);
        var entry = (await App.ListCookLogAsync(sam, chili)).Single();
        await Assert.That(entry.Note).IsEqualTo("Needed more salt");
        await Assert
            .That(entry.Verdicts.Single(v => v.EaterName == "Robin").Note)
            .IsEqualTo("Too spicy");
    }

    [Test]
    public async Task A_recipe_nobody_cooked_has_no_summary_and_no_entries()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");

        await Assert.That(await App.GetCookLogSummaryAsync(sam, chili)).IsNull();
        await Assert.That(await App.ListCookLogAsync(sam, chili)).IsEmpty();
    }

    [Test]
    public async Task The_scale_is_kept_exactly_and_is_one_when_not_given()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");

        var third = await App.RecordSuccessfullyAsync(
            sam,
            chili,
            CreateCookLogDraft(numerator: 2, denominator: 6)
        );
        var plain = await App.RecordSuccessfullyAsync(sam, chili, CreateCookLogDraft());

        var kept = await App.ListCookLogAsync(sam, chili);
        await Assert.That(third.Scale).IsEqualTo(new Rational(1, 3));
        await Assert.That(plain.Scale).IsEqualTo(Rational.One);
        await Assert
            .That(kept.Select(e => e.Scale))
            .IsEquivalentTo([new Rational(1, 3), Rational.One]);
    }

    [Test]
    [Arguments(0L, 1L)]
    [Arguments(1L, null)]
    public async Task A_scale_that_is_not_an_exact_fraction_above_zero_is_refused_and_records_nothing(
        long? numerator,
        long? denominator
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");

        var refused = await App.Record(
            sam,
            chili,
            CreateCookLogDraft(numerator: numerator, denominator: denominator)
        );

        await Assert.That(refused.HasError<CookLogScaleInvalid>()).IsTrue();
        await Assert.That(await App.ListCookLogAsync(sam, chili)).IsEmpty();
    }

    [Test]
    public async Task A_date_in_the_future_is_refused_with_its_problem_but_a_day_ahead_is_allowed_for_a_time_zone()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var chili = await App.MakeRecipe(sam, "Chili");

        var tomorrow = await App.Record(sam, chili, CreateCookLogDraft(Today.AddDays(1)));
        var later = await App.Record(sam, chili, CreateCookLogDraft(Today.AddDays(2)));

        await Assert.That(tomorrow.IsSuccess).IsTrue();
        await Assert
            .That(later.Errors.OfType<CookLogDateInvalid>().Single().Problem)
            .IsEqualTo(CookLogDateProblem.Future);
        await Assert.That((await App.ListCookLogAsync(sam, chili)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_date_before_1900_or_none_at_all_is_refused_with_its_problem()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");

        var old = await App.Record(sam, chili, CreateCookLogDraft(new DateOnly(1899, 12, 31)));
        var first = await App.Record(sam, chili, CreateCookLogDraft(new DateOnly(1900, 1, 1)));
        var missing = await App.Record(
            sam,
            chili,
            new CookLogEntryInput(null, null, null, null, [])
        );

        await Assert
            .That(old.Errors.OfType<CookLogDateInvalid>().Single().Problem)
            .IsEqualTo(CookLogDateProblem.TooOld);
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert
            .That(missing.Errors.OfType<CookLogDateInvalid>().Single().Problem)
            .IsEqualTo(CookLogDateProblem.Missing);
        await Assert.That((await App.ListCookLogAsync(sam, chili)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_note_over_its_limit_is_refused_and_one_at_the_limit_is_kept()
    {
        var sam = await App.CreateHouseholdAsync();
        var samEater = await App.AddEater(sam, "Sam");
        var chili = await App.MakeRecipe(sam, "Chili");

        var atLimit = await App.Record(
            sam,
            chili,
            CreateCookLogDraft(note: new string('a', CookLogRules.NoteMaxLength))
        );
        var over = await App.Record(
            sam,
            chili,
            CreateCookLogDraft(note: new string('a', CookLogRules.NoteMaxLength + 1))
        );
        var verdictOver = await App.Record(
            sam,
            chili,
            CreateCookLogDraft(
                verdicts:
                [
                    CreateVerdictDraft(
                        samEater.Id,
                        Verdict.Liked,
                        new string('a', CookLogRules.VerdictNoteMaxLength + 1)
                    ),
                ]
            )
        );

        await Assert.That(atLimit.IsSuccess).IsTrue();
        await Assert
            .That(over.Errors.OfType<CookLogNoteTooLong>().Single().Limit)
            .IsEqualTo(CookLogRules.NoteMaxLength);
        await Assert
            .That(verdictOver.Errors.OfType<CookLogNoteTooLong>().Single().Limit)
            .IsEqualTo(CookLogRules.VerdictNoteMaxLength);
        await Assert
            .That(verdictOver.Errors.OfType<CookLogNoteTooLong>().Single().EaterId)
            .IsEqualTo(samEater.Id);
        await Assert.That(over.Errors.OfType<CookLogNoteTooLong>().Single().EaterId).IsNull();
        await Assert.That((await App.ListCookLogAsync(sam, chili)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_verdict_for_someone_outside_the_household_or_twice_for_one_eater_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEater(sam, "Robin");
        var chili = await App.MakeRecipe(sam, "Chili");

        var outsider = Guid.NewGuid();
        var stranger = await App.Record(
            sam,
            chili,
            CreateCookLogDraft(verdicts: [CreateVerdictDraft(outsider, Verdict.Liked)])
        );
        var twice = await App.Record(
            sam,
            chili,
            CreateCookLogDraft(
                verdicts:
                [
                    CreateVerdictDraft(robin.Id, Verdict.Liked),
                    CreateVerdictDraft(robin.Id, Verdict.Refused),
                ]
            )
        );

        await Assert
            .That(stranger.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.UnknownEater);
        await Assert
            .That(stranger.Errors.OfType<CookLogVerdictInvalid>().Single().EaterId)
            .IsEqualTo(outsider);
        await Assert
            .That(twice.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.RepeatedEater);
        await Assert
            .That(twice.Errors.OfType<CookLogVerdictInvalid>().Single().EaterId)
            .IsEqualTo(robin.Id);
        await Assert.That(await App.ListCookLogAsync(sam, chili)).IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_is_not_there_cannot_be_cooked()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        await App.Send<Result>(new DeleteRecipe(sam, chili.Id));

        var recorded = await App.Record(sam, chili, CreateCookLogDraft());

        await Assert.That(recorded.HasError<NoSuchRecipe>()).IsTrue();
    }
}
