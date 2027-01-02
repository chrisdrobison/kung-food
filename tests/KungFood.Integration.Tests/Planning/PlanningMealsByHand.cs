using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class PlanningMealsByHand
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_week_nobody_planned_reads_as_an_empty_week_with_the_households_eaters()
    {
        var sam = await App.CreateHouseholdAsync();

        var view = await App.Read(sam);

        await Assert.That(view.Monday).IsEqualTo(Week);
        await Assert.That(view.Meals).IsEmpty();
        await Assert.That(view.Eaters.Select(e => e.Id)).Contains(sam.AccountId);
    }

    [Test]
    public async Task A_recipe_added_to_Tuesday_is_kept_with_its_title_its_scale_and_every_eater()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        var added = await App.Plan(sam, chili, GetDay(1));

        var read = await App.Read(sam);
        var meal = read.GetMealOn(GetDay(1), 0);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(meal.Title).IsEqualTo("Chili");
        await Assert.That(meal.Meal.RecipeId).IsEqualTo(chili.Id);
        await Assert.That(meal.Meal.Kind).IsEqualTo(PlannedMealKind.Recipe);
        await Assert.That(meal.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(meal.Everyone).IsTrue();
        await Assert.That(meal.EaterIds).Contains(sam.AccountId).And.Contains(robin.Id);
        await Assert.That(meal.EaterIds).IsEquivalentTo(read.Eaters.Select(e => e.Id));
        await Assert.That(meal.RecipeGone).IsFalse();
        await Assert.That(added.Value.Meals.Single().Meal.Id).IsEqualTo(meal.Meal.Id);
    }

    [Test]
    public async Task A_planned_recipe_is_read_with_its_photo_and_its_time()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateTimedRecipeAsync(sam, "Chili", 40);
        var photo = await new PhotoWorld(App, sam, chili).AddAsync(
            GeneratedPictures.CreatePng(400, 300)
        );

        await App.Plan(sam, chili, GetDay(1));

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(meal.Photo!.Id).IsEqualTo(photo.Value.Id);
        await Assert.That(meal.ShownMinutes).IsEqualTo(40);
    }

    [Test]
    public async Task A_scale_is_kept_as_the_exact_fraction_given()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        await App.Plan(sam, chili, GetDay(3), 2, 1);
        await App.Plan(sam, chili, GetDay(3), 3, 2);

        var view = await App.Read(sam);
        await Assert.That(view.GetMealOn(GetDay(3), 0).Meal.Scale).IsEqualTo(new Rational(2, 1));
        await Assert.That(view.GetMealOn(GetDay(3), 1).Meal.Scale).IsEqualTo(new Rational(3, 2));
    }

    [Test]
    public async Task A_scale_that_is_not_a_positive_exact_number_is_refused_and_plans_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        var zero = await App.Plan(sam, chili, GetDay(1), 0, 1);
        var half = await App.Plan(sam, chili, GetDay(1), 1, null);

        await Assert.That(zero.HasError<PlannedMealScaleInvalid>()).IsTrue();
        await Assert.That(half.HasError<PlannedMealScaleInvalid>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Eating_out_has_no_recipe_and_no_title_and_keeps_a_trimmed_note()
    {
        var sam = await App.CreateHouseholdAsync();

        var added = await App.PlanEatingOut(sam, GetDay(2), "  Pizza place  ");

        var meal = (await App.Read(sam)).GetMealOn(GetDay(2), 0);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(meal.Meal.Kind).IsEqualTo(PlannedMealKind.EatingOut);
        await Assert.That(meal.Meal.RecipeId).IsNull();
        await Assert.That(meal.Title).IsNull();
        await Assert.That(meal.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(meal.Meal.Note).IsEqualTo("Pizza place");
    }

    [Test]
    public async Task A_kind_that_does_not_go_with_its_recipe_or_source_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));
        var source = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        Task<Result<WeekPlanView>> Add(
            PlannedMealKind kind,
            Guid? recipe,
            Guid? of,
            long? raised
        ) =>
            App.Send<Result<WeekPlanView>>(
                new AddPlannedMeal(
                    sam,
                    Week,
                    GetDay(3),
                    kind,
                    recipe,
                    null,
                    null,
                    null,
                    null,
                    of,
                    raised,
                    raised
                )
            );

        var noRecipe = await Add(PlannedMealKind.Recipe, null, null, null);
        var outWithRecipe = await Add(PlannedMealKind.EatingOut, chili.Id, null, null);
        var leftoversWithRecipe = await Add(PlannedMealKind.Leftovers, chili.Id, source, null);
        var recipeWithSource = await Add(PlannedMealKind.Recipe, chili.Id, source, null);
        var outWithRaise = await Add(PlannedMealKind.EatingOut, null, null, 2);

        foreach (
            var refused in new[]
            {
                noRecipe,
                outWithRecipe,
                leftoversWithRecipe,
                recipeWithSource,
                outWithRaise,
            }
        )
            await Assert.That(refused.HasError<PlannedMealKindInvalid>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_note_one_over_the_limit_is_refused_and_one_at_it_is_kept_trimmed()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        var tooLong = await App.Plan(
            sam,
            chili,
            GetDay(1),
            note: new string('x', WeekPlanRules.NoteMaxLength + 1)
        );
        var fits = await App.Plan(
            sam,
            chili,
            GetDay(1),
            note: "  " + new string('x', WeekPlanRules.NoteMaxLength) + " "
        );

        await Assert.That(tooLong.HasError<PlannedMealNoteTooLong>()).IsTrue();
        await Assert.That(fits.IsSuccess).IsTrue();
        await Assert
            .That((await App.Read(sam)).Meals.Single().Meal.Note!.Length)
            .IsEqualTo(WeekPlanRules.NoteMaxLength);
    }

    [Test]
    public async Task Only_the_chosen_eaters_eat_and_the_meal_says_it_is_not_everyone()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        await App.Plan(sam, chili, GetDay(1), eaters: [robin.Id]);

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(meal.EaterIds).IsEquivalentTo([robin.Id]);
        await Assert.That(meal.Everyone).IsFalse();
    }

    [Test]
    public async Task Eaters_who_are_none_unknown_or_named_twice_are_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        var none = await App.Plan(sam, chili, GetDay(1), eaters: []);
        var unknown = await App.Plan(sam, chili, GetDay(1), eaters: [Guid.NewGuid()]);
        var twice = await App.Plan(sam, chili, GetDay(1), eaters: [sam.AccountId, sam.AccountId]);

        await Assert
            .That(none.Errors.OfType<PlannedMealEatersInvalid>().Single().Problem)
            .IsEqualTo(PlannedMealEatersProblem.Empty);
        await Assert
            .That(unknown.Errors.OfType<PlannedMealEatersInvalid>().Single().Problem)
            .IsEqualTo(PlannedMealEatersProblem.Unknown);
        await Assert
            .That(twice.Errors.OfType<PlannedMealEatersInvalid>().Single().Problem)
            .IsEqualTo(PlannedMealEatersProblem.Repeated);
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task An_eater_who_leaves_the_household_stops_showing_on_the_meal()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));
        var before = (await App.Read(sam)).GetMealOn(GetDay(1), 0);

        await App.Send<Result>(new RemoveEater(sam, robin.Id));

        var week = await App.Read(sam);
        var meal = week.GetMealOn(GetDay(1), 0);
        await Assert.That(before.EaterIds).Contains(robin.Id);
        await Assert.That(week.Eaters.Select(e => e.Id)).DoesNotContain(robin.Id);
        await Assert.That(meal.EaterIds).DoesNotContain(robin.Id).And.Contains(sam.AccountId);
        await Assert.That(meal.EaterIds).IsEquivalentTo(week.Eaters.Select(e => e.Id));
        await Assert.That(meal.Everyone).IsTrue();
    }

    [Test]
    public async Task A_day_outside_the_week_is_refused_and_the_last_day_of_it_is_not()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        var before = await App.Plan(sam, chili, Week.AddDays(-1));
        var after = await App.Plan(sam, chili, NextWeek);
        var lastDay = await App.Plan(sam, chili, GetDay(6));

        await Assert.That(before.HasError<PlannedPlaceInvalid>()).IsTrue();
        await Assert.That(after.HasError<PlannedPlaceInvalid>()).IsTrue();
        await Assert.That(lastDay.IsSuccess).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_week_that_is_not_a_Monday_is_refused_to_read_and_to_change()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");

        var read = await App.Send<Result<WeekPlanView>>(new GetWeekPlan(sam, GetDay(1)));
        var added = await App.Plan(sam, chili, GetDay(1), week: GetDay(1));

        await Assert
            .That(read.Errors.OfType<WeekInvalid>().Single().Problem)
            .IsEqualTo(WeekProblem.NotMonday);
        await Assert.That(added.HasError<WeekInvalid>()).IsTrue();
    }

    [Test]
    public async Task A_day_holds_at_most_twelve_meals_and_another_day_still_takes_one()
    {
        var sam = await App.CreateHouseholdAsync();
        for (var meal = 0; meal < WeekPlanRules.MaxMealsPerDay; meal++)
            await App.PlanEatingOut(sam, GetDay(4));

        var thirteenth = await App.PlanEatingOut(sam, GetDay(4));
        var otherDay = await App.PlanEatingOut(sam, GetDay(5));

        await Assert.That(thirteenth.HasError<PlanDayFull>()).IsTrue();
        await Assert.That(otherDay.IsSuccess).IsTrue();
        await Assert
            .That((await App.Read(sam)).Meals.Count(m => m.Meal.Day == GetDay(4)))
            .IsEqualTo(WeekPlanRules.MaxMealsPerDay);
    }

    [Test]
    public async Task Meals_added_to_a_day_come_back_in_the_order_they_were_added()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var bread = await App.CreateRecipeAsync(sam, "Bread");

        await App.Plan(sam, soup, GetDay(2));
        await App.Plan(sam, bread, GetDay(2));

        var view = await App.Read(sam);
        await Assert
            .That(view.GetTitlesOn(GetDay(2)))
            .IsEquivalentTo(["Soup", "Bread"], CollectionOrdering.Matching);
        await Assert.That(view.GetPositionsOn(GetDay(2))).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task A_custom_meal_keeps_what_was_typed_cleaned_with_its_eaters_and_note()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");

        var added = await App.PlanCustom(
            sam,
            GetDay(2),
            "  Frozen   pizza ",
            note: "Two of them",
            eaters: [robin.Id]
        );

        var meal = (await App.Read(sam)).GetMealOn(GetDay(2), 0);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(meal.Meal.Kind).IsEqualTo(PlannedMealKind.Custom);
        await Assert.That(meal.Title).IsEqualTo("Frozen pizza");
        await Assert.That(meal.Meal.RecipeId).IsNull();
        await Assert.That(meal.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(meal.Meal.Note).IsEqualTo("Two of them");
        await Assert.That(meal.EaterIds).IsEquivalentTo([robin.Id]);
    }

    [Test]
    public async Task A_custom_title_that_is_missing_blank_or_one_over_the_limit_is_refused_and_one_at_it_is_kept()
    {
        var sam = await App.CreateHouseholdAsync();
        var atLimit = new string('x', WeekPlanRules.CustomTitleMaxLength);

        var missing = await App.PlanCustom(sam, GetDay(1), null);
        var blank = await App.PlanCustom(sam, GetDay(1), "   ");
        var over = await App.PlanCustom(sam, GetDay(1), atLimit + "x");
        var fits = await App.PlanCustom(sam, GetDay(1), "  " + atLimit + "  ");

        foreach (var refused in new[] { missing, blank, over })
            await Assert
                .That(refused.Errors.OfType<PlannedMealTitleInvalid>().Single().Limit)
                .IsEqualTo(WeekPlanRules.CustomTitleMaxLength);
        await Assert.That(fits.IsSuccess).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Single().Title).IsEqualTo(atLimit);
    }

    [Test]
    public async Task A_custom_meal_takes_no_recipe_source_or_scale_and_no_other_kind_takes_a_title()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));
        var source = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        Task<Result<WeekPlanView>> Add(
            PlannedMealKind kind,
            Guid? recipe = null,
            Guid? of = null,
            long? raised = null,
            string? title = null
        ) =>
            App.Send<Result<WeekPlanView>>(
                new AddPlannedMeal(
                    sam,
                    Week,
                    GetDay(3),
                    kind,
                    recipe,
                    null,
                    null,
                    null,
                    null,
                    of,
                    raised,
                    raised,
                    title
                )
            );

        var refusals = new[]
        {
            await Add(PlannedMealKind.Custom, recipe: chili.Id, title: "Pizza"),
            await Add(PlannedMealKind.Custom, of: source, title: "Pizza"),
            await Add(PlannedMealKind.Custom, raised: 2, title: "Pizza"),
            await Add(PlannedMealKind.Recipe, recipe: chili.Id, title: "Pizza"),
            await Add(PlannedMealKind.EatingOut, title: "Pizza"),
            await Add(PlannedMealKind.Leftovers, title: "Pizza"),
            await Add(PlannedMealKind.Leftovers, raised: 2),
        };

        foreach (var refused in refusals)
            await Assert.That(refused.HasError<PlannedMealKindInvalid>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_custom_meal_keeps_its_title_through_a_change_and_a_move()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.PlanCustom(sam, GetDay(1), "Dinner at Mom's");
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        await App.Change(sam, meal, null, null, [sam.AccountId], "Bring dessert");
        await App.Place(sam, meal, GetDay(4), 0);

        var read = (await App.Read(sam)).GetMealOn(GetDay(4), 0);
        await Assert.That(read.Title).IsEqualTo("Dinner at Mom's");
        await Assert.That(read.Meal.Note).IsEqualTo("Bring dessert");
    }

    [Test]
    public async Task A_custom_meal_is_in_its_own_week_and_household_only()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();

        await App.PlanCustom(sam, GetDay(1), "Frozen pizza");

        await Assert.That((await App.Read(alex)).Meals).IsEmpty();
        await Assert.That((await App.Read(sam, NextWeek)).Meals).IsEmpty();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(1);
    }
}
