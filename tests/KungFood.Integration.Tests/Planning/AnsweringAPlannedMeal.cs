using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class AnsweringAPlannedMeal
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Caller Sam, Recipe Dal, Guid Meal)> PlanDalOnTuesdayAsync()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        await App.Plan(sam, dal, GetDay(1), 2, 1);
        return (sam, dal, await App.GetOnlyMealOnAsync(sam, GetDay(1)));
    }

    private Task<Result<CookLogEntry>> RecordAgainst(
        Caller who,
        Recipe recipe,
        Guid mealId,
        CookLogEntryInput draft,
        DateOnly? week = null
    ) =>
        App.Send<Result<CookLogEntry>>(
            new RecordCookLogEntry(
                who,
                recipe.Id,
                draft,
                new PlannedMealReference(week ?? Week, mealId)
            )
        );

    private Task<Result<WeekPlanView>> Skip(
        Caller who,
        Guid mealId,
        bool skipped,
        DateOnly today
    ) =>
        App.Send<Result<WeekPlanView>>(
            new SetPlannedMealSkipped(who, Week, mealId, skipped, today)
        );

    [Test]
    public async Task A_meal_nobody_answered_reads_without_an_outcome()
    {
        var (sam, _, _) = await PlanDalOnTuesdayAsync();

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);

        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert.That(meal.Entry).IsNull();
    }

    [Test]
    public async Task Recording_a_cook_against_the_meal_makes_it_cooked_with_the_verdicts_and_the_recipe_has_the_entry()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");

        var recorded = await RecordAgainst(
            sam,
            dal,
            mealId,
            CreateCookLogDraft(
                numerator: 2,
                denominator: 1,
                verdicts:
                [
                    CreateVerdictDraft(sam.AccountId, Verdict.Loved),
                    CreateVerdictDraft(robin.Id, Verdict.Refused, "Too spicy"),
                ]
            )
        );

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(recorded.Value.PlannedMealId).IsEqualTo(mealId);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.Cooked);
        await Assert.That(meal.Entry!.Id).IsEqualTo(recorded.Value.Id);
        await Assert.That(meal.Entry.CookedOn).IsEqualTo(Today);
        await Assert
            .That(meal.Entry.Verdicts.Select(v => (v.EaterId, v.Verdict)))
            .IsEquivalentTo([(sam.AccountId, Verdict.Loved), (robin.Id, Verdict.Refused)]);
        var entries = await App.ListCookLogAsync(sam, dal);
        await Assert.That(entries).HasSingleItem();
        await Assert.That(entries[0].Scale).IsEqualTo(new Rational(2, 1));
    }

    [Test]
    public async Task Deleting_the_entry_makes_the_meal_unanswered_again()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        var recorded = await RecordAgainst(sam, dal, mealId, CreateCookLogDraft());

        await App.Send<Result>(new DeleteCookLogEntry(sam, dal.Id, recorded.Value.Id));

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert.That(meal.Entry).IsNull();
    }

    [Test]
    public async Task Changing_the_entry_shows_on_the_meal_and_keeps_the_link()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        var recorded = await RecordAgainst(
            sam,
            dal,
            mealId,
            CreateCookLogDraft(verdicts: [CreateVerdictDraft(sam.AccountId, Verdict.Liked)])
        );

        await App.Change(
            sam,
            recorded.Value,
            CreateCookLogDraft(verdicts: [CreateVerdictDraft(sam.AccountId, Verdict.Refused)])
        );

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.Cooked);
        await Assert.That(meal.Entry!.Verdicts.Single().Verdict).IsEqualTo(Verdict.Refused);
    }

    [Test]
    public async Task A_second_entry_against_the_same_meal_is_refused_and_the_first_stays()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        var first = await RecordAgainst(sam, dal, mealId, CreateCookLogDraft(note: "first"));

        var second = await RecordAgainst(sam, dal, mealId, CreateCookLogDraft(note: "second"));

        await Assert.That(second.HasError<PlannedMealAlreadyRecorded>()).IsTrue();
        await Assert
            .That((await App.ListCookLogAsync(sam, dal)).Select(e => e.Id))
            .IsEquivalentTo([first.Value.Id]);
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Entry!.Note)
            .IsEqualTo("first");
    }

    [Test]
    public async Task A_meal_of_another_recipe_is_refused_and_nothing_is_recorded()
    {
        var (sam, _, mealId) = await PlanDalOnTuesdayAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");

        var refused = await RecordAgainst(sam, soup, mealId, CreateCookLogDraft());

        await Assert.That(refused.HasError<PlannedMealRecipeMismatch>()).IsTrue();
        await Assert.That(await App.ListCookLogAsync(sam, soup)).IsEmpty();
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.None);
    }

    [Test]
    public async Task Eating_out_and_leftovers_can_be_neither_recorded_nor_skipped()
    {
        var (sam, dal, dalMeal) = await PlanDalOnTuesdayAsync();
        await App.PlanEatingOut(sam, GetDay(2));
        await App.PlanLeftovers(sam, dalMeal, GetDay(3));
        var eatingOut = await App.GetOnlyMealOnAsync(sam, GetDay(2));
        var leftovers = await App.GetOnlyMealOnAsync(sam, GetDay(3));

        var recordOut = await RecordAgainst(sam, dal, eatingOut, CreateCookLogDraft());
        var recordLeftovers = await RecordAgainst(sam, dal, leftovers, CreateCookLogDraft());
        var skipOut = await Skip(sam, eatingOut, true, GetDay(6));
        var skipLeftovers = await Skip(sam, leftovers, true, GetDay(6));
        var unskipLeftovers = await Skip(sam, leftovers, false, GetDay(6));

        foreach (var refused in new[] { recordOut, recordLeftovers })
            await Assert.That(refused.HasError<PlannedMealNotRecipeMeal>()).IsTrue();
        foreach (var refused in new[] { skipOut, skipLeftovers, unskipLeftovers })
            await Assert.That(refused.HasError<PlannedMealNotRecipeMeal>()).IsTrue();
        await Assert.That(await App.ListCookLogAsync(sam, dal)).IsEmpty();
        await Assert
            .That((await App.Read(sam)).Meals.Count(m => m.Outcome != PlannedOutcome.None))
            .IsEqualTo(0);
    }

    [Test]
    public async Task Another_household_cannot_record_against_or_skip_the_meal()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        var (_, alex) = await App.CreateTwoHouseholdsAsync();
        var theirDal = await App.CreateRecipeAsync(alex, "Dal");

        var record = await RecordAgainst(alex, theirDal, mealId, CreateCookLogDraft());
        var recordOurs = await RecordAgainst(alex, dal, mealId, CreateCookLogDraft());
        var skip = await Skip(alex, mealId, true, GetDay(6));

        await Assert.That(record.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(recordOurs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(skip.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.None);
        await Assert.That(await App.ListCookLogAsync(sam, dal)).IsEmpty();
    }

    [Test]
    public async Task A_meal_the_week_does_not_have_and_a_week_that_is_not_a_monday_are_refused()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();

        var unknown = await RecordAgainst(sam, dal, Guid.NewGuid(), CreateCookLogDraft());
        var otherWeek = await RecordAgainst(sam, dal, mealId, CreateCookLogDraft(), NextWeek);
        var notMonday = await RecordAgainst(sam, dal, mealId, CreateCookLogDraft(), GetDay(1));
        var skipUnknown = await Skip(sam, Guid.NewGuid(), true, GetDay(6));

        await Assert.That(unknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(otherWeek.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(notMonday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That(skipUnknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(await App.ListCookLogAsync(sam, dal)).IsEmpty();
    }

    [Test]
    public async Task Removing_the_meal_from_the_plan_keeps_the_entry_on_the_recipe()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        await RecordAgainst(sam, dal, mealId, CreateCookLogDraft());

        await App.Remove(sam, mealId);

        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
        await Assert.That(await App.ListCookLogAsync(sam, dal)).HasSingleItem();
    }

    [Test]
    public async Task A_cook_not_made_from_the_plan_leaves_the_meal_unanswered()
    {
        var (sam, dal, _) = await PlanDalOnTuesdayAsync();

        await App.Record(sam, dal, CreateCookLogDraft());

        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.None);
    }

    [Test]
    public async Task Skipping_marks_the_meal_not_cooked_when_and_undoing_asks_again()
    {
        var (sam, _, mealId) = await PlanDalOnTuesdayAsync();
        var at = new DateTimeOffset(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);
        App.Clock.Set(at);

        var skipped = await Skip(sam, mealId, true, GetDay(2));
        var skippedAgain = await Skip(sam, mealId, true, GetDay(2));
        var shown = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        var undone = await Skip(sam, mealId, false, GetDay(2));

        await Assert.That(skipped.IsSuccess).IsTrue();
        await Assert.That(skippedAgain.IsSuccess).IsTrue();
        await Assert.That(shown.Outcome).IsEqualTo(PlannedOutcome.Skipped);
        await Assert.That(shown.Meal.SkippedAt).IsEqualTo(at);
        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.None);
    }

    [Test]
    public async Task A_meal_can_be_skipped_on_its_day_but_not_before_it()
    {
        var (sam, _, mealId) = await PlanDalOnTuesdayAsync();

        var early = await Skip(sam, mealId, true, GetDay(0));
        var onTheDay = await Skip(sam, mealId, true, GetDay(1));

        await Assert.That(early.HasError<PlannedMealInTheFuture>()).IsTrue();
        await Assert.That(onTheDay.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_meal_with_an_entry_cannot_be_skipped()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        await RecordAgainst(sam, dal, mealId, CreateCookLogDraft());

        var skipped = await Skip(sam, mealId, true, GetDay(2));

        await Assert.That(skipped.HasError<PlannedMealAlreadyRecorded>()).IsTrue();
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.Cooked);
    }

    [Test]
    public async Task Recording_against_a_skipped_meal_reads_it_cooked_and_deleting_the_entry_asks_again()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        await Skip(sam, mealId, true, GetDay(2));

        var recorded = await RecordAgainst(sam, dal, mealId, CreateCookLogDraft());
        var whileRecorded = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await App.Send<Result>(new DeleteCookLogEntry(sam, dal.Id, recorded.Value.Id));

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(whileRecorded.Outcome).IsEqualTo(PlannedOutcome.Cooked);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert.That(meal.Meal.SkippedAt).IsNull();
    }

    [Test]
    public async Task Each_week_reads_its_own_meals_outcomes()
    {
        var (sam, dal, mealId) = await PlanDalOnTuesdayAsync();
        await App.Plan(sam, dal, NextWeek.AddDays(1), week: NextWeek);
        await RecordAgainst(sam, dal, mealId, CreateCookLogDraft());

        var next = await App.Read(sam, NextWeek);

        await Assert.That(next.Meals.Single().Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert
            .That((await App.Read(sam)).Meals.Single().Outcome)
            .IsEqualTo(PlannedOutcome.Cooked);
    }

    [Test]
    public async Task A_meal_whose_recipe_was_deleted_reads_gone_without_an_outcome()
    {
        var (sam, dal, _) = await PlanDalOnTuesdayAsync();

        await App.Send<Result>(new DeleteRecipe(sam, dal.Id));

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(meal.RecipeGone).IsTrue();
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
    }
}
