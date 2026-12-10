using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.CookLog.CookLogScenes;

namespace KungFood.Specs.CookLog;

public class RecordingACook
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    [Test]
    public async Task A_cook_with_two_eaters_is_recorded_and_the_recipe_shows_it()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var robin = await AddEater(system, sam, "Robin");
        var chili = await MakeRecipe(system, sam, "Chili");

        var recorded = await Record(
            system,
            sam,
            chili,
            Draft(
                note: "Needed more salt",
                verdicts:
                [
                    Says(sam.AccountId, Verdict.Loved),
                    Says(robin.Id, Verdict.Refused, "Too spicy"),
                ]
            )
        );

        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(recorded.Value.CookedOn).IsEqualTo(Today);
        await Assert.That(recorded.Value.Scale).IsEqualTo(Rational.One);
        await Assert.That(recorded.Value.RecordedBy).IsEqualTo(sam.AccountId);
        await Assert
            .That(recorded.Value.RecordedAt)
            .IsEqualTo(system.Fake<FakeClock>().GetUtcNow());
        var summary = await SummaryOf(system, sam, chili);
        await Assert.That(summary!.LastCookedOn).IsEqualTo(Today);
        await Assert.That(summary.TimesCooked).IsEqualTo(1);
        await Assert
            .That(summary.Verdicts.Select(v => (v.EaterName, v.Verdict)))
            .IsEquivalentTo([("Robin", Verdict.Refused), ("Sam", Verdict.Loved)]);
        var entry = (await Entries(system, sam, chili)).Single();
        await Assert.That(entry.Note).IsEqualTo("Needed more salt");
        await Assert
            .That(entry.Verdicts.Single(v => v.EaterName == "Robin").Note)
            .IsEqualTo("Too spicy");
    }

    [Test]
    public async Task A_recipe_nobody_cooked_has_no_summary_and_no_entries()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");

        await Assert.That(await SummaryOf(system, sam, chili)).IsNull();
        await Assert.That(await Entries(system, sam, chili)).IsEmpty();
    }

    [Test]
    public async Task The_scale_is_kept_exactly_and_is_one_when_not_given()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");

        var third = await Recorded(system, sam, chili, Draft(numerator: 2, denominator: 6));
        var plain = await Recorded(system, sam, chili, Draft());

        await Assert.That(third.Scale).IsEqualTo(new Rational(1, 3));
        await Assert.That(plain.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    [Arguments(0L, 1L)]
    [Arguments(1L, 0L)]
    [Arguments(-1L, 2L)]
    [Arguments(1L, null)]
    [Arguments(null, 2L)]
    [Arguments(1_000_001L, 1L)]
    public async Task A_scale_that_is_not_an_exact_fraction_above_zero_is_refused(
        long? numerator,
        long? denominator
    )
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");

        var refused = await Record(
            system,
            sam,
            chili,
            Draft(numerator: numerator, denominator: denominator)
        );

        await Assert.That(refused.HasError<CookLogScaleInvalid>()).IsTrue();
        await Assert.That(await Entries(system, sam, chili)).IsEmpty();
    }

    [Test]
    public async Task A_date_in_the_future_is_refused_but_a_day_ahead_is_allowed_for_a_time_zone()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");

        var tomorrow = await Record(system, sam, chili, Draft(Today.AddDays(1)));
        var later = await Record(system, sam, chili, Draft(Today.AddDays(2)));

        await Assert.That(tomorrow.IsSuccess).IsTrue();
        await Assert
            .That(later.Errors.OfType<CookLogDateInvalid>().Single().Problem)
            .IsEqualTo(CookLogDateProblem.Future);
        await Assert.That((await Entries(system, sam, chili)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_date_before_1900_or_none_at_all_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");

        var old = await Record(system, sam, chili, Draft(new DateOnly(1899, 12, 31)));
        var first = await Record(system, sam, chili, Draft(new DateOnly(1900, 1, 1)));
        var missing = await Record(
            system,
            sam,
            chili,
            new CookLogDraft(null, null, null, null, [])
        );

        await Assert
            .That(old.Errors.OfType<CookLogDateInvalid>().Single().Problem)
            .IsEqualTo(CookLogDateProblem.TooOld);
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert
            .That(missing.Errors.OfType<CookLogDateInvalid>().Single().Problem)
            .IsEqualTo(CookLogDateProblem.Missing);
    }

    [Test]
    public async Task Notes_are_trimmed_and_a_blank_one_is_none()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");

        var padded = await Recorded(system, sam, chili, Draft(note: "  Good  "));
        var blank = await Recorded(system, sam, chili, Draft(note: "   "));

        await Assert.That(padded.Note).IsEqualTo("Good");
        await Assert.That(blank.Note).IsNull();
    }

    [Test]
    public async Task A_note_over_its_limit_is_refused_and_one_at_the_limit_is_kept()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");

        var atLimit = await Record(
            system,
            sam,
            chili,
            Draft(note: new string('a', CookLogRules.NoteMaxLength))
        );
        var over = await Record(
            system,
            sam,
            chili,
            Draft(note: new string('a', CookLogRules.NoteMaxLength + 1))
        );
        var verdictOver = await Record(
            system,
            sam,
            chili,
            Draft(
                verdicts:
                [
                    Says(
                        sam.AccountId,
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
    }

    [Test]
    public async Task A_verdict_for_someone_outside_the_household_or_twice_for_one_eater_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var robin = await AddEater(system, sam, "Robin");
        var chili = await MakeRecipe(system, sam, "Chili");

        var stranger = await Record(
            system,
            sam,
            chili,
            Draft(verdicts: [Says(Guid.NewGuid(), Verdict.Liked)])
        );
        var twice = await Record(
            system,
            sam,
            chili,
            Draft(verdicts: [Says(robin.Id, Verdict.Liked), Says(robin.Id, Verdict.Refused)])
        );

        await Assert
            .That(stranger.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.UnknownEater);
        await Assert
            .That(twice.Errors.OfType<CookLogVerdictInvalid>().Single().Problem)
            .IsEqualTo(CookLogVerdictProblem.RepeatedEater);
        await Assert.That(await Entries(system, sam, chili)).IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_is_not_there_cannot_be_cooked()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = await MakeRecipe(system, sam, "Chili");
        await system.Send<Result>(new DeleteRecipe(sam.Caller, chili.Id));

        var recorded = await Record(system, sam, chili, Draft());

        await Assert.That(recorded.HasError<NoSuchRecipe>()).IsTrue();
    }
}
