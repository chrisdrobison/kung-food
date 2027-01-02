using KungFood.Domain.Blobs;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Images;
using KungFood.Domain.Planning;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class ReadingAWeekPlan
{
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", Guid.NewGuid(), []);
    private static readonly Eater Robin = new(Guid.NewGuid(), "Robin", null, []);

    private static readonly IReadOnlyDictionary<Guid, CookLogEntry> NoAnswers =
        new Dictionary<Guid, CookLogEntry>();

    private static readonly IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> NoFoods =
        new Dictionary<Guid, IReadOnlyList<LineFood>>();

    private static WeekPlanView Read(
        WeekPlan plan,
        IReadOnlyDictionary<Guid, RecipeListing>? listings = null,
        IReadOnlyDictionary<Guid, CookLogEntry>? answers = null,
        params Eater[] roster
    ) =>
        WeekPlanRules.BuildView(
            plan,
            roster.Length == 0 ? [Sam, Robin] : roster,
            listings ?? new Dictionary<Guid, RecipeListing>(),
            answers ?? NoAnswers,
            NoFoods
        );

    private static RecipeListing CreateListing(
        PlannedMeal meal,
        string title,
        int? total = null,
        int? prep = null,
        int? cook = null,
        RecipePhoto? photo = null
    ) =>
        new(
            meal.RecipeId!.Value,
            title,
            Noon,
            Photo: photo,
            TotalMinutes: total,
            PrepMinutes: prep,
            CookMinutes: cook
        );

    private static Dictionary<Guid, RecipeListing> CreateListingsById(
        params RecipeListing[] listings
    ) => listings.ToDictionary(l => l.Id);

    private static RecipePhoto CreatePhoto(Guid recipeId) =>
        new(
            Guid.NewGuid(),
            recipeId,
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            400,
            300,
            RecipePhotoState.Ready,
            Sam.Id,
            Noon
        );

    private static CookLogEntry CreateCookLogEntry(Guid mealId, params EaterVerdict[] verdicts) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 12, 15),
            Rational.One,
            null,
            Sam.Id,
            Noon,
            verdicts,
            mealId
        );

    [Test]
    public async Task An_empty_plan_reads_as_an_empty_week_with_the_roster()
    {
        var view = Read(Empty);

        await Assert.That(view.Monday).IsEqualTo(Week);
        await Assert.That(view.Meals).IsEmpty();
        await Assert.That(view.Eaters.Select(e => e.Name)).IsEquivalentTo(["Sam", "Robin"]);
        await Assert.That(view.AddedToShoppingAt).IsNull();
    }

    [Test]
    public async Task A_recipe_meal_has_the_photo_and_shown_time_of_its_recipe_and_leftovers_only_the_photo()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var rice = CreateRecipeMeal(GetDayOfWeek(1), "Rice");
        var photo = CreatePhoto(dal.RecipeId!.Value);
        var left = CreateLeftoversMeal(dal, GetDayOfWeek(2));
        var view = Read(
            CreatePlan(dal, rice, left, CreateEatingOutMeal(GetDayOfWeek(3))),
            CreateListingsById(
                CreateListing(dal, "Dal", total: 40, photo: photo),
                CreateListing(rice, "Rice", prep: 5, cook: 15)
            )
        );

        var of = (PlannedMeal meal) => view.Meals.Single(m => m.Meal.Id == meal.Id);
        await Assert.That(of(dal).Photo).IsEqualTo(photo);
        await Assert.That(of(dal).ShownMinutes).IsEqualTo(40);
        await Assert.That(of(rice).Photo).IsNull();
        await Assert.That(of(rice).ShownMinutes).IsEqualTo(20);
        await Assert.That(of(left).Photo).IsEqualTo(photo);
        await Assert.That(of(left).ShownMinutes).IsNull();
        var out_ = view.Meals.Single(m => m.Meal.Kind == PlannedMealKind.EatingOut);
        await Assert.That(out_.Photo).IsNull();
        await Assert.That(out_.ShownMinutes).IsNull();
    }

    [Test]
    public async Task A_gone_recipe_has_no_photo_or_time()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");

        var meal = Read(CreatePlan(dal, CreateLeftoversMeal(dal, GetDayOfWeek(2)))).Meals;

        await Assert.That(meal.All(m => m.Photo is null && m.ShownMinutes is null)).IsTrue();
    }

    [Test]
    public async Task A_recipe_meal_shows_the_current_title_of_its_recipe()
    {
        var chili = CreateRecipeMeal(GetDayOfWeek(1), "Chili", eaters: [Sam.Id, Robin.Id]);

        var view = Read(
            CreatePlan(chili),
            CreateListingsById(CreateListing(chili, "Chili con carne"))
        );

        var meal = view.Meals.Single();
        await Assert.That(meal.Title).IsEqualTo("Chili con carne");
        await Assert.That(meal.RecipeGone).IsFalse();
        await Assert.That(meal.RecipeId).IsEqualTo(chili.RecipeId);
    }

    [Test]
    public async Task A_recipe_that_is_gone_keeps_the_title_it_was_planned_with()
    {
        var chili = CreateRecipeMeal(GetDayOfWeek(1), "Chili");

        var meal = Read(CreatePlan(chili)).Meals.Single();

        await Assert.That(meal.RecipeGone).IsTrue();
        await Assert.That(meal.Title).IsEqualTo("Chili");
        await Assert.That(meal.Meal.RecipeId).IsEqualTo(chili.RecipeId);
    }

    [Test]
    public async Task Eating_out_has_no_title_and_is_never_gone()
    {
        var meal = Read(CreatePlan(CreateEatingOutMeal(GetDayOfWeek(2)))).Meals.Single();

        await Assert.That(meal.Title).IsNull();
        await Assert.That(meal.RecipeGone).IsFalse();
        await Assert.That(meal.RecipeId).IsNull();
    }

    [Test]
    public async Task Everyone_is_set_when_every_eater_of_the_household_eats_and_not_when_only_some_do()
    {
        var all = CreateRecipeMeal(GetDayOfWeek(1), "Chili", eaters: [Sam.Id, Robin.Id]);
        var some = CreateRecipeMeal(GetDayOfWeek(2), "Soup", eaters: [Robin.Id]);

        var view = Read(CreatePlan(all, some));

        await Assert.That(view.Meals[0].Everyone).IsTrue();
        await Assert.That(view.Meals[1].Everyone).IsFalse();
        await Assert.That(view.Meals[1].EaterIds).IsEquivalentTo([Robin.Id]);
    }

    [Test]
    public async Task An_eater_who_left_the_household_stops_showing_on_the_meal()
    {
        var chili = CreateRecipeMeal(GetDayOfWeek(1), "Chili", eaters: [Sam.Id, Robin.Id]);

        var meal = Read(CreatePlan(chili), null, null, Sam).Meals.Single();

        await Assert.That(meal.EaterIds).IsEquivalentTo([Sam.Id]);
        await Assert.That(meal.Everyone).IsTrue();
    }

    [Test]
    public async Task Leftovers_name_the_meal_they_are_of_and_its_day_and_the_source_lists_them_by_day()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var late = CreateLeftoversMeal(dal, GetDayOfWeek(4));
        var early = CreateLeftoversMeal(dal, GetDayOfWeek(2));
        var plan = CreatePlan(dal, late, early);

        var view = Read(plan, CreateListingsById(CreateListing(dal, "Dal")));

        var leftovers = view.Meals.Single(m => m.Meal.Id == early.Id);
        await Assert.That(leftovers.Title).IsEqualTo("Dal");
        await Assert.That(leftovers.RecipeId).IsEqualTo(dal.RecipeId);
        await Assert.That(leftovers.SourceDay).IsEqualTo(GetDayOfWeek(1));
        await Assert.That(leftovers.RecipeGone).IsFalse();
        await Assert.That(leftovers.Meal.RecipeId).IsNull();
        var source = view.Meals.Single(m => m.Meal.Id == dal.Id);
        await Assert
            .That(source.LeftoverIds)
            .IsEquivalentTo(
                [early.Id, late.Id],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Leftovers_of_a_gone_recipe_say_it_is_gone_under_the_title_of_the_meal()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var plan = CreatePlan(dal, CreateLeftoversMeal(dal, GetDayOfWeek(3)));

        var view = Read(plan);

        await Assert.That(view.Meals.All(m => m.RecipeGone)).IsTrue();
        await Assert.That(view.Meals.All(m => m.Title == "Dal")).IsTrue();
    }

    [Test]
    public async Task A_recipe_meal_with_an_entry_is_cooked_with_the_verdicts_in_name_order()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var entry = CreateCookLogEntry(
            dal.Id,
            new EaterVerdict(Sam.Id, "Sam", Verdict.Loved, null),
            new EaterVerdict(Robin.Id, "Robin", Verdict.Refused, "Too spicy")
        );

        var meal = Read(
            CreatePlan(dal),
            null,
            new Dictionary<Guid, CookLogEntry> { [dal.Id] = entry }
        )
            .Meals.Single();

        await Assert.That(meal.Outcome).IsEqualTo(PlannedOutcome.Cooked);
        await Assert.That(meal.Entry!.Id).IsEqualTo(entry.Id);
        await Assert
            .That(meal.Entry.Verdicts.Select(v => v.EaterName))
            .IsEquivalentTo(["Robin", "Sam"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_cooked_meal_that_was_also_skipped_reads_cooked_and_a_skipped_one_reads_skipped()
    {
        var cooked = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var skipped = CreateRecipeMeal(GetDayOfWeek(2), "Soup");
        var plan = CreatePlan(cooked, skipped);
        plan = WeekPlanRules.Skip(plan, cooked.Id, Noon)!;
        plan = WeekPlanRules.Skip(plan, skipped.Id, Noon)!;

        var view = Read(
            plan,
            null,
            new Dictionary<Guid, CookLogEntry> { [cooked.Id] = CreateCookLogEntry(cooked.Id) }
        );

        await Assert.That(view.Meals[0].Outcome).IsEqualTo(PlannedOutcome.Cooked);
        await Assert.That(view.Meals[1].Outcome).IsEqualTo(PlannedOutcome.Skipped);
    }

    [Test]
    public async Task A_meal_nobody_answered_and_the_meals_that_are_not_recipe_meals_have_no_outcome()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var plan = CreatePlan(
            dal,
            CreateEatingOutMeal(GetDayOfWeek(2)),
            CreateLeftoversMeal(dal, GetDayOfWeek(3))
        );

        var view = Read(plan);

        await Assert.That(view.Meals.All(m => m.Outcome == PlannedOutcome.None)).IsTrue();
        await Assert.That(view.Meals.All(m => m.Entry is null)).IsTrue();
    }

    [Test]
    public async Task The_week_says_when_it_was_added_to_the_shopping_list()
    {
        var plan = WeekPlanRules.MarkAddedToShopping(
            CreatePlan(CreateEatingOutMeal(GetDayOfWeek(1))),
            Noon,
            new Dictionary<Guid, KungFood.Kitchen.Rational>()
        );

        await Assert.That(Read(plan).AddedToShoppingAt).IsEqualTo(Noon);
    }

    [Test]
    public async Task Leftovers_that_name_no_meal_have_no_title_recipe_or_source_day_and_are_never_gone()
    {
        var meal = Read(CreatePlan(CreateUnlinkedLeftoversMeal(GetDayOfWeek(2)))).Meals.Single();

        await Assert.That(meal.Title).IsNull();
        await Assert.That(meal.RecipeId).IsNull();
        await Assert.That(meal.SourceDay).IsNull();
        await Assert.That(meal.RecipeGone).IsFalse();
        await Assert.That(meal.FoodConflicts).IsEmpty();
    }

    [Test]
    public async Task A_custom_meal_is_called_what_was_typed_and_has_no_recipe()
    {
        var meal = Read(CreatePlan(CreateCustomMeal(GetDayOfWeek(2), "Frozen pizza")))
            .Meals.Single();

        await Assert.That(meal.Title).IsEqualTo("Frozen pizza");
        await Assert.That(meal.RecipeId).IsNull();
        await Assert.That(meal.RecipeGone).IsFalse();
        await Assert.That(meal.FoodConflicts).IsEmpty();
    }
}
