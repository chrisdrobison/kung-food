using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class UsingFoodByItsDate
{
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", null, []);
    private static readonly DateOnly Today = GetDayOfWeek(2);
    private static readonly DateOnly Thursday = GetDayOfWeek(3);
    private static readonly DateOnly Friday = GetDayOfWeek(4);
    private static readonly DateOnly Saturday = GetDayOfWeek(5);
    private const string Thigh = "chicken thigh";

    private sealed record Dish(CandidateRecipe Recipe, IReadOnlyList<LineFood> Lines);

    private static LineFood CreateLineFood(
        string name,
        FoodCategory category = FoodCategory.Vegetable
    ) => new(Guid.NewGuid(), new Food(name, name, [], category, FoodAisle.Produce));

    private static Dish CreateDishWithFoods(string title, params string[] foods) =>
        new(new CandidateRecipe(Guid.NewGuid(), title), [.. foods.Select(f => CreateLineFood(f))]);

    private static Dish CreatePlainDish(string title) =>
        CreateDishWithFoods(title, $"{title}-food");

    private static ProposalVerdict CreateVerdict(Dish dish, Verdict verdict) =>
        new(dish.Recipe.Id, Sam.Id, Sam.Name, verdict);

    private static IReadOnlyDictionary<string, FoodUseBy> CreateUseByDates(
        params (string Food, DateOnly Date)[] dated
    ) => dated.ToDictionary(d => d.Food, d => new FoodUseBy(d.Date, d.Date));

    private static WeekProposal Propose(
        IReadOnlyList<Dish> dishes,
        PantryFirst setting,
        IReadOnlyDictionary<string, FoodUseBy>? useBy,
        IReadOnlyList<DateOnly>? nights = null,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        IReadOnlyList<WeekPreference>? preferences = null,
        IReadOnlyList<PlannedRecipe>? planned = null,
        Eater? eater = null,
        IReadOnlyDictionary<Guid, DateOnly>? lastCooked = null
    ) =>
        WeekProposer.Propose(
            new WeekProposalFacts(
                [.. dishes.Select(d => d.Recipe)],
                verdicts ?? [],
                lastCooked ?? new Dictionary<Guid, DateOnly>(),
                planned ?? [],
                new HashSet<Guid>(),
                [.. (nights ?? [Today]).Select(d => new ProposalNight(d, [eater ?? Sam], null))],
                Today,
                new HashSet<Guid>(),
                dishes.ToDictionary(d => d.Recipe.Id, d => d.Lines),
                Week,
                null,
                0,
                preferences,
                setting,
                dishes.SelectMany(d => d.Lines).Select(l => l.Food.Id).ToHashSet(),
                dishes.ToDictionary(d => d.Recipe.Id, _ => 0),
                new HashSet<string>(),
                useBy
            )
        );

    private static IReadOnlyList<string> GetPickTitles(WeekProposal proposal) =>
        [.. proposal.Days.Select(d => d.Pick!.Title)];

    private static IReadOnlyList<string> GetReasons(WeekProposal proposal, int day = 0) =>
        proposal.Days[day].Pick!.Reasons;

    private static IReadOnlyList<string> GetUseByReasons(WeekProposal proposal, int day = 0) =>
        [.. GetReasons(proposal, day).Where(r => r.StartsWith("Uses the ") && r.Contains(" by "))];

    private static (IReadOnlyList<Dish> Dishes, Dish Thighs) CreateThighAmongLovedMeals()
    {
        var thighs = CreateDishWithFoods("Thigh bake", Thigh, "rice");
        var others = Enumerable.Range(0, 3).Select(i => CreatePlainDish($"Loved {i}"));
        return ([thighs, .. others], thighs);
    }

    private static IReadOnlyList<ProposalVerdict> CreateLovedVerdictsExcept(
        IEnumerable<Dish> dishes,
        Dish tolerated
    ) =>
        [
            .. dishes.Select(d =>
                CreateVerdict(d, d == tolerated ? Verdict.Tolerated : Verdict.Loved)
            ),
        ];

    [Test]
    public async Task A_recipe_that_uses_a_food_dated_by_Thursday_is_proposed_on_or_before_Thursday_and_says_so()
    {
        var (dishes, thighs) = CreateThighAmongLovedMeals();
        var verdicts = CreateLovedVerdictsExcept(dishes, thighs);
        IReadOnlyList<DateOnly> nights = [Today, Thursday, Friday];

        var free = Propose(dishes, PantryFirst.Most, null, nights, verdicts);
        var dated = Propose(
            dishes,
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday)),
            nights,
            verdicts
        );

        await Assert.That(GetPickTitles(free)).DoesNotContain("Thigh bake");
        var day = dated.Days.Single(d => d.Pick!.Title == "Thigh bake");
        await Assert.That(day.Day <= Thursday).IsTrue();
        await Assert.That(day.Pick!.Reasons).Contains("Uses the chicken thigh by Thursday");
    }

    [Test]
    public async Task Use_the_pantry_earns_six_points_a_food_and_avoid_the_store_twenty()
    {
        var thighs = CreateDishWithFoods("Thigh bake", Thigh);
        var loved = CreatePlainDish("Loved and long ago");
        var longAgo = new Dictionary<Guid, DateOnly> { [loved.Recipe.Id] = GetDayOfWeek(-60) };
        var fresh = new Dictionary<Guid, DateOnly> { [thighs.Recipe.Id] = GetDayOfWeek(-20) };
        var cooked = longAgo.Concat(fresh).ToDictionary();
        var verdicts = new[]
        {
            CreateVerdict(loved, Verdict.Loved),
            CreateVerdict(thighs, Verdict.Tolerated),
        };
        var dates = CreateUseByDates((Thigh, Thursday));

        var some = Propose(
            [thighs, loved],
            PantryFirst.Some,
            dates,
            verdicts: verdicts,
            lastCooked: cooked
        );
        var most = Propose(
            [thighs, loved],
            PantryFirst.Most,
            dates,
            verdicts: verdicts,
            lastCooked: cooked
        );

        await Assert.That(GetPickTitles(some)).IsEquivalentTo(["Loved and long ago"]);
        await Assert.That(GetPickTitles(most)).IsEquivalentTo(["Thigh bake"]);
    }

    [Test]
    public async Task Use_the_pantry_earns_more_than_a_loved_recipe_is_worth()
    {
        var thighs = CreateDishWithFoods("Thigh bake", Thigh);
        var loved = CreatePlainDish("Loved");
        var verdicts = new[]
        {
            CreateVerdict(loved, Verdict.Loved),
            CreateVerdict(thighs, Verdict.Tolerated),
        };

        var proposal = Propose(
            [thighs, loved],
            PantryFirst.Some,
            CreateUseByDates((Thigh, Thursday)),
            verdicts: verdicts
        );

        await Assert.That(GetPickTitles(proposal)).IsEquivalentTo(["Thigh bake"]);
    }

    [Test]
    public async Task Only_the_first_recipe_that_uses_the_food_earns_the_points()
    {
        var first = CreateDishWithFoods("Thigh bake", Thigh, "rice");
        var second = CreateDishWithFoods("Thigh curry", Thigh, "lime");
        var lovedOnes = new[] { CreatePlainDish("Loved one"), CreatePlainDish("Loved two") };
        Dish[] dishes = [first, second, .. lovedOnes];
        var verdicts = new[]
        {
            CreateVerdict(first, Verdict.Tolerated),
            CreateVerdict(second, Verdict.Tolerated),
            CreateVerdict(lovedOnes[0], Verdict.Loved),
            CreateVerdict(lovedOnes[1], Verdict.Loved),
        };

        var proposal = Propose(
            dishes,
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday)),
            [Today, Thursday],
            verdicts
        );

        await Assert
            .That(GetPickTitles(proposal).Count(p => p is "Thigh bake" or "Thigh curry"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_meal_already_planned_that_uses_the_food_in_time_leaves_no_points_or_words_for_a_pick()
    {
        var planned = CreateDishWithFoods("Planned thigh", Thigh);
        var thighs = CreateDishWithFoods("Thigh bake", Thigh, "rice");
        var loved = CreatePlainDish("Loved");
        var verdicts = new[]
        {
            CreateVerdict(thighs, Verdict.Tolerated),
            CreateVerdict(loved, Verdict.Loved),
        };

        var proposal = Propose(
            [planned, thighs, loved],
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday)),
            verdicts: verdicts,
            planned: [new PlannedRecipe(GetDayOfWeek(1), planned.Recipe.Id)]
        );

        await Assert.That(GetPickTitles(proposal)).IsEquivalentTo(["Loved"]);
        await Assert.That(GetUseByReasons(proposal)).IsEmpty();
        await Assert
            .That(proposal.Days[0].Alternates.SelectMany(a => a.Reasons))
            .DoesNotContain("Uses the chicken thigh by Thursday");
    }

    [Test]
    public async Task A_food_dated_Thursday_and_nowhere_else_is_to_buy_on_Saturday()
    {
        var thighs = CreateDishWithFoods("Thigh bake", Thigh);
        var plain = CreatePlainDish("Plain");
        var verdicts = new[]
        {
            CreateVerdict(thighs, Verdict.Liked),
            CreateVerdict(plain, Verdict.Tolerated),
        };

        var untouched = Propose([thighs, plain], PantryFirst.Most, null, [Saturday], verdicts);
        var past = Propose(
            [thighs, plain],
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday)),
            [Saturday],
            verdicts
        );
        var enough = Propose(
            [thighs, plain],
            PantryFirst.Most,
            CreateUseByDates((Thigh, Saturday)),
            [Saturday],
            verdicts
        );

        await Assert.That(GetPickTitles(untouched)).IsEquivalentTo(["Thigh bake"]);
        await Assert.That(GetPickTitles(past)).IsEquivalentTo(["Plain"]);
        await Assert.That(GetPickTitles(enough)).IsEquivalentTo(["Thigh bake"]);
    }

    [Test]
    public async Task A_recipe_with_an_allergen_of_the_night_is_not_proposed_for_the_food_it_uses_up()
    {
        var allergic = new Eater(Guid.NewGuid(), "Robin", null, [])
        {
            FoodExclusions = [new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)],
        };
        var satay = CreateDishWithFoods("Satay", Thigh, "peanut");
        var salad = CreatePlainDish("Salad");

        var proposal = Propose(
            [satay, salad],
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday)),
            eater: allergic
        );

        await Assert.That(GetPickTitles(proposal)).IsEquivalentTo(["Salad"]);
        await Assert.That(proposal.Days[0].Alternates.Select(a => a.Title)).DoesNotContain("Satay");
    }

    [Test]
    public async Task A_wish_for_seafood_wins_over_a_dated_food_in_a_poultry_recipe()
    {
        var chicken = CreateDishWithFoods("Thigh bake", Thigh);
        var fish = new Dish(
            new CandidateRecipe(Guid.NewGuid(), "Baked fish"),
            [CreateLineFood("salmon", FoodCategory.Seafood)]
        );
        var wish = new WeekPreference(
            PreferenceKind.Nights,
            MealKind.FromGroup(FoodCategory.Seafood),
            1
        );

        var proposal = Propose(
            [chicken, fish],
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday)),
            [Thursday],
            preferences: [wish]
        );

        await Assert.That(GetPickTitles(proposal)).IsEquivalentTo(["Baked fish"]);
    }

    [Test]
    public async Task Shop_freely_ignores_the_dates()
    {
        var (dishes, thighs) = CreateThighAmongLovedMeals();
        var verdicts = CreateLovedVerdictsExcept(dishes, thighs);
        IReadOnlyList<DateOnly> nights = [Today, Thursday, Friday];

        var without = Propose(dishes, PantryFirst.Off, null, nights, verdicts);
        var given = Propose(
            dishes,
            PantryFirst.Off,
            CreateUseByDates((Thigh, Thursday)),
            nights,
            verdicts
        );

        await Assert.That(GetPickTitles(given)).IsEquivalentTo(GetPickTitles(without));
        await Assert
            .That(given.Days.SelectMany(d => d.Pick!.Reasons))
            .IsEquivalentTo(without.Days.SelectMany(d => d.Pick!.Reasons));
    }

    [Test]
    public async Task A_food_dated_after_the_week_or_before_today_earns_nothing()
    {
        var (dishes, thighs) = CreateThighAmongLovedMeals();
        var verdicts = CreateLovedVerdictsExcept(dishes, thighs);
        IReadOnlyList<DateOnly> nights = [Today, Thursday, Friday];

        var later = Propose(
            dishes,
            PantryFirst.Most,
            CreateUseByDates((Thigh, GetDayOfWeek(7))),
            nights,
            verdicts
        );
        var past = Propose(
            dishes,
            PantryFirst.Most,
            new Dictionary<string, FoodUseBy> { [Thigh] = new(null, GetDayOfWeek(1)) },
            nights,
            verdicts
        );

        await Assert.That(GetPickTitles(later)).DoesNotContain("Thigh bake");
        await Assert.That(GetPickTitles(past)).DoesNotContain("Thigh bake");
    }

    [Test]
    public async Task A_dated_food_is_found_among_more_than_forty_better_recipes()
    {
        var thighs = CreateDishWithFoods("Thigh bake", Thigh);
        var better = Enumerable.Range(0, 45).Select(i => CreatePlainDish($"Better {i}")).ToList();
        Dish[] dishes = [thighs, .. better];
        var verdicts = better.Select(d => CreateVerdict(d, Verdict.Loved)).ToList();

        var proposal = Propose(
            dishes,
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday)),
            verdicts: verdicts
        );

        await Assert.That(GetPickTitles(proposal)).IsEquivalentTo(["Thigh bake"]);
    }

    [Test]
    public async Task A_meal_earns_for_at_most_three_foods()
    {
        string[] foodsOfFour = ["t1", "t2", "t3", "t4"];
        string[] foodsOfThree = ["t5", "t6", "t7"];
        var four = CreateDishWithFoods("Four", foodsOfFour);
        var three = CreateDishWithFoods("Three", foodsOfThree);
        var verdicts = new[]
        {
            CreateVerdict(four, Verdict.Tolerated),
            CreateVerdict(three, Verdict.Loved),
        };

        var proposal = Propose(
            [four, three],
            PantryFirst.Most,
            CreateUseByDates([.. foodsOfFour.Concat(foodsOfThree).Select(f => (f, Thursday))]),
            verdicts: verdicts
        );

        await Assert.That(GetPickTitles(proposal)).IsEquivalentTo(["Three"]);
    }

    [Test]
    public async Task The_pick_names_the_foods_it_uses_up_soonest_first_at_most_two_after_the_wish_and_before_the_pantry()
    {
        var dish = CreateDishWithFoods("Thigh and greens", Thigh, "spinach", "kale", "rice");
        var wish = new WeekPreference(
            PreferenceKind.UseFood,
            FoodId: Thigh,
            FoodName: "Chicken thigh"
        );

        var two = Propose(
            [dish],
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday), ("spinach", Friday)),
            preferences: [wish]
        );
        var three = Propose(
            [dish],
            PantryFirst.Most,
            CreateUseByDates(("kale", Saturday), ("spinach", Friday), (Thigh, Thursday))
        );

        await Assert
            .That(GetReasons(two))
            .IsEquivalentTo(
                [
                    "Uses the chicken thigh you asked for",
                    "Uses the chicken thigh by Thursday and the spinach by Friday",
                    "Pantry has the main foods",
                ],
                CollectionOrdering.Matching
            );
        await Assert
            .That(GetUseByReasons(three))
            .IsEquivalentTo(["Uses the chicken thigh by Thursday and the spinach by Friday"]);
    }

    [Test]
    public async Task An_alternate_says_it_uses_the_food_against_the_rest_of_the_week()
    {
        var first = CreateDishWithFoods("Thigh bake", Thigh);
        var second = CreateDishWithFoods("Thigh curry", Thigh);

        var proposal = Propose(
            [first, second],
            PantryFirst.Most,
            CreateUseByDates((Thigh, Thursday))
        );

        await Assert.That(GetUseByReasons(proposal).Count).IsEqualTo(1);
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .Contains("Uses the chicken thigh by Thursday");
    }
}
