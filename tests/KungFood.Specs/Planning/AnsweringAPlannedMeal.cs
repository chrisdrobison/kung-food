using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.Planning.PlanningScenes;
using Scenes = KungFood.Specs.CookLog.CookLogScenes;

namespace KungFood.Specs.Planning;

public class AnsweringAPlannedMeal
{
    private static async Task<(
        SpecSystem System,
        SignedUpAccount Sam,
        Recipe Dal,
        Guid Meal
    )> DalOnTuesday()
    {
        var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var dal = await MakeRecipe(system, sam, "Dal");
        await PlanRecipe(system, sam, dal, Day(1), 2, 1);
        return (system, sam, dal, MealOn(await Read(system, sam), Day(1), 0).Meal.Id);
    }

    private static Task<Result<CookLogEntry>> RecordAgainst(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        Guid mealId,
        CookLogDraft draft,
        DateOnly? week = null
    ) =>
        system.Send<Result<CookLogEntry>>(
            new RecordCookLogEntry(
                who.Caller,
                recipe.Id,
                draft,
                new PlannedMealReference(week ?? Week, mealId)
            )
        );

    private static Task<Result<WeekPlanView>> Skip(
        SpecSystem system,
        SignedUpAccount who,
        Guid mealId,
        bool skipped,
        DateOnly today
    ) =>
        system.Send<Result<WeekPlanView>>(
            new SkipPlannedMeal(who.Caller, Week, mealId, skipped, today)
        );

    [Test]
    public async Task A_meal_nobody_answered_reads_without_an_outcome()
    {
        var (system, sam, _, _) = await DalOnTuesday();
        await using var _ = system;

        var meal = MealOn(await Read(system, sam), Day(1), 0);

        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert.That(meal.Entry).IsNull();
    }

    [Test]
    public async Task Recording_a_cook_against_the_meal_makes_it_cooked_with_the_verdicts_and_the_recipe_has_the_entry()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        var robin = await Scenes.AddEater(system, sam, "Robin");

        var recorded = await RecordAgainst(
            system,
            sam,
            dal,
            mealId,
            Scenes.Draft(
                numerator: 2,
                denominator: 1,
                verdicts:
                [
                    Scenes.Says(sam.AccountId, Verdict.Loved),
                    Scenes.Says(robin.Id, Verdict.Refused, "Too spicy"),
                ]
            )
        );

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(recorded.Value.PlannedMealId).IsEqualTo(mealId);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.Cooked);
        await Assert.That(meal.Entry!.Id).IsEqualTo(recorded.Value.Id);
        await Assert.That(meal.Entry.CookedOn).IsEqualTo(Scenes.Today);
        await Assert
            .That(meal.Entry.Verdicts.Select(v => (v.EaterName, v.Verdict)))
            .IsEquivalentTo([("Robin", Verdict.Refused), ("Sam", Verdict.Loved)]);
        var entries = await Scenes.Entries(system, sam, dal);
        await Assert.That(entries).HasSingleItem();
        await Assert.That(entries[0].Scale).IsEqualTo(new Rational(2, 1));
    }

    [Test]
    public async Task Deleting_the_entry_makes_the_meal_unanswered_again()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        var recorded = await RecordAgainst(system, sam, dal, mealId, Scenes.Draft());

        await system.Send<Result>(new DeleteCookLogEntry(sam.Caller, dal.Id, recorded.Value.Id));

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert.That(meal.Entry).IsNull();
    }

    [Test]
    public async Task Changing_the_entry_shows_on_the_meal_and_keeps_the_link()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        var recorded = await RecordAgainst(
            system,
            sam,
            dal,
            mealId,
            Scenes.Draft(verdicts: [Scenes.Says(sam.AccountId, Verdict.Liked)])
        );

        await system.Send<Result<CookLogEntry>>(
            new ChangeCookLogEntry(
                sam.Caller,
                dal.Id,
                recorded.Value.Id,
                Scenes.Draft(verdicts: [Scenes.Says(sam.AccountId, Verdict.Refused)])
            )
        );

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.Cooked);
        await Assert.That(meal.Entry!.Verdicts.Single().Verdict).IsEqualTo(Verdict.Refused);
    }

    [Test]
    public async Task A_second_entry_against_the_same_meal_is_refused_and_the_first_stays()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        var first = await RecordAgainst(system, sam, dal, mealId, Scenes.Draft(note: "first"));

        var second = await RecordAgainst(system, sam, dal, mealId, Scenes.Draft(note: "second"));

        await Assert.That(second.HasError<PlannedMealAlreadyRecorded>()).IsTrue();
        var entries = await Scenes.Entries(system, sam, dal);
        await Assert.That(entries.Select(e => e.Id)).IsEquivalentTo([first.Value.Id]);
        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Entry!.Note)
            .IsEqualTo("first");
    }

    [Test]
    public async Task A_meal_of_another_recipe_is_refused_and_nothing_is_recorded()
    {
        var (system, sam, _, mealId) = await DalOnTuesday();
        await using var _ = system;
        var soup = await MakeRecipe(system, sam, "Soup");

        var refused = await RecordAgainst(system, sam, soup, mealId, Scenes.Draft());

        await Assert.That(refused.HasError<PlannedMealOtherRecipe>()).IsTrue();
        await Assert.That(await Scenes.Entries(system, sam, soup)).IsEmpty();
        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.None);
    }

    [Test]
    public async Task Eating_out_and_leftovers_can_be_neither_recorded_nor_skipped()
    {
        var (system, sam, dal, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanEatingOut(system, sam, Day(2));
        await PlanLeftovers(system, sam, dalMeal, Day(3));
        var week = await Read(system, sam);
        var eatingOut = MealOn(week, Day(2), 0).Meal.Id;
        var leftovers = MealOn(week, Day(3), 0).Meal.Id;

        var recordOut = await RecordAgainst(system, sam, dal, eatingOut, Scenes.Draft());
        var recordLeftovers = await RecordAgainst(system, sam, dal, leftovers, Scenes.Draft());
        var skipOut = await Skip(system, sam, eatingOut, true, Day(6));
        var skipLeftovers = await Skip(system, sam, leftovers, true, Day(6));
        var unskipLeftovers = await Skip(system, sam, leftovers, false, Day(6));

        await Assert.That(recordOut.HasError<PlannedMealNotRecipeMeal>()).IsTrue();
        await Assert.That(recordLeftovers.HasError<PlannedMealNotRecipeMeal>()).IsTrue();
        await Assert.That(skipOut.HasError<PlannedMealNotRecipeMeal>()).IsTrue();
        await Assert.That(skipLeftovers.HasError<PlannedMealNotRecipeMeal>()).IsTrue();
        await Assert.That(unskipLeftovers.HasError<PlannedMealNotRecipeMeal>()).IsTrue();
        await Assert.That(await Scenes.Entries(system, sam, dal)).IsEmpty();
        await Assert
            .That((await Read(system, sam)).Meals.Count(m => m.Outcome != PlannedOutcome.None))
            .IsEqualTo(0);
    }

    [Test]
    public async Task Another_household_cannot_record_against_or_skip_the_meal()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var theirDal = await MakeRecipe(system, alex, "Dal");

        var record = await RecordAgainst(system, alex, theirDal, mealId, Scenes.Draft());
        var recordOurs = await RecordAgainst(system, alex, dal, mealId, Scenes.Draft());
        var skip = await Skip(system, alex, mealId, true, Day(6));

        await Assert.That(record.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(recordOurs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(skip.HasError<NoSuchPlannedMeal>()).IsTrue();
        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert.That(await Scenes.Entries(system, sam, dal)).IsEmpty();
    }

    [Test]
    public async Task A_meal_the_week_does_not_have_and_a_week_that_is_not_a_monday_are_refused()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;

        var unknown = await RecordAgainst(system, sam, dal, Guid.NewGuid(), Scenes.Draft());
        var otherWeek = await RecordAgainst(system, sam, dal, mealId, Scenes.Draft(), NextWeek);
        var notMonday = await RecordAgainst(system, sam, dal, mealId, Scenes.Draft(), Day(1));
        var skipUnknown = await Skip(system, sam, Guid.NewGuid(), true, Day(6));

        await Assert.That(unknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(otherWeek.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(notMonday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That(skipUnknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(await Scenes.Entries(system, sam, dal)).IsEmpty();
    }

    [Test]
    public async Task Removing_the_meal_from_the_plan_keeps_the_entry_on_the_recipe()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        await RecordAgainst(system, sam, dal, mealId, Scenes.Draft());

        await system.Send<Result<WeekPlanView>>(new RemovePlannedMeal(sam.Caller, Week, mealId));

        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
        await Assert.That(await Scenes.Entries(system, sam, dal)).HasSingleItem();
    }

    [Test]
    public async Task A_cook_not_made_from_the_plan_leaves_the_meal_unanswered()
    {
        var (system, sam, dal, _) = await DalOnTuesday();
        await using var _ = system;

        await Scenes.Record(system, sam, dal, Scenes.Draft());

        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.None);
    }

    [Test]
    public async Task Skipping_marks_the_meal_not_cooked_and_undoing_asks_again()
    {
        var (system, sam, _, mealId) = await DalOnTuesday();
        await using var _ = system;

        var skipped = await Skip(system, sam, mealId, true, Day(2));
        var skippedAgain = await Skip(system, sam, mealId, true, Day(2));
        var shown = MealOn(await Read(system, sam), Day(1), 0);
        var undone = await Skip(system, sam, mealId, false, Day(2));

        await Assert.That(skipped.IsSuccess).IsTrue();
        await Assert.That(skippedAgain.IsSuccess).IsTrue();
        await Assert.That(shown.Outcome).IsEqualTo(PlannedOutcome.Skipped);
        await Assert.That(shown.Meal.SkippedAt).IsEqualTo(system.Fake<FakeClock>().GetUtcNow());
        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.None);
    }

    [Test]
    public async Task A_meal_can_be_skipped_on_its_day_but_not_before_it()
    {
        var (system, sam, _, mealId) = await DalOnTuesday();
        await using var _ = system;

        var early = await Skip(system, sam, mealId, true, Day(0));
        var onTheDay = await Skip(system, sam, mealId, true, Day(1));

        await Assert.That(early.HasError<PlannedMealInTheFuture>()).IsTrue();
        await Assert.That(onTheDay.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_meal_with_an_entry_cannot_be_skipped()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        await RecordAgainst(system, sam, dal, mealId, Scenes.Draft());

        var skipped = await Skip(system, sam, mealId, true, Day(2));

        await Assert.That(skipped.HasError<PlannedMealAlreadyRecorded>()).IsTrue();
        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Outcome)
            .IsEqualTo(PlannedOutcome.Cooked);
    }

    [Test]
    public async Task Recording_against_a_skipped_meal_clears_the_skip_and_deleting_the_entry_asks_again()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        await Skip(system, sam, mealId, true, Day(2));

        var recorded = await RecordAgainst(system, sam, dal, mealId, Scenes.Draft());
        await system.Send<Result>(new DeleteCookLogEntry(sam.Caller, dal.Id, recorded.Value.Id));

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert.That(meal.Meal.SkippedAt).IsNull();
    }

    [Test]
    public async Task Recording_against_a_skipped_meal_reads_it_cooked()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        await Skip(system, sam, mealId, true, Day(2));

        await RecordAgainst(system, sam, dal, mealId, Scenes.Draft());

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.Cooked);
    }

    [Test]
    public async Task Each_week_reads_its_own_meals_outcomes()
    {
        var (system, sam, dal, mealId) = await DalOnTuesday();
        await using var _ = system;
        await PlanRecipe(system, sam, dal, NextWeek.AddDays(1), week: NextWeek);
        await RecordAgainst(system, sam, dal, mealId, Scenes.Draft());

        var next = await Read(system, sam, NextWeek);

        await Assert.That(next.Meals.Single().Outcome).IsEqualTo(PlannedOutcome.None);
        await Assert
            .That((await Read(system, sam)).Meals.Single().Outcome)
            .IsEqualTo(PlannedOutcome.Cooked);
    }

    [Test]
    public async Task A_meal_whose_recipe_was_deleted_reads_gone_without_an_outcome()
    {
        var (system, sam, dal, _) = await DalOnTuesday();
        await using var _ = system;

        await system.Send<Result>(new DeleteRecipe(sam.Caller, dal.Id));

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.RecipeGone).IsTrue();
        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.None);
    }
}
