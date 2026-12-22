using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class SolvingTheWeek
{
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", null, []);

    private sealed record Dish(CandidateRecipe Recipe, params LineFood[] Lines);

    private static LineFood CreateLineFood(string name, FoodCategory category) =>
        new(Guid.NewGuid(), new Food(name, name, [], category, FoodAisle.Produce));

    private static Dish CreatePoultryDish(string title) =>
        new(
            new CandidateRecipe(Guid.NewGuid(), title),
            CreateLineFood("chicken", FoodCategory.Poultry)
        );

    private static Dish CreateFishDish(string title) =>
        new(
            new CandidateRecipe(Guid.NewGuid(), title),
            CreateLineFood("salmon", FoodCategory.Seafood)
        );

    private static Dish CreateGreensDish(string title, params string[] foods) =>
        new(
            new CandidateRecipe(Guid.NewGuid(), title),
            [.. foods.Select(f => CreateLineFood(f, FoodCategory.Vegetable))]
        );

    private static Dish CreatePlainDish(string title) =>
        new(new CandidateRecipe(Guid.NewGuid(), title));

    private static IEnumerable<Dish> CreateDecoyDishes(int count) =>
        Enumerable.Range(0, count).Select(i => CreateGreensDish($"Decoy {i}", $"decoy-food-{i}"));

    private static WeekProposal Propose(
        IEnumerable<Dish> dishes,
        IReadOnlyList<DateOnly> days,
        IReadOnlyList<(Dish Dish, DateOnly Day)>? planned = null,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        DateOnly? monday = null,
        int? budget = null
    )
    {
        var all = dishes.ToList();
        var known = all.Concat((planned ?? []).Select(p => p.Dish)).ToList();
        return WeekProposer.Propose(
            new WeekProposalFacts(
                [.. all.Select(d => d.Recipe)],
                verdicts ?? [],
                new Dictionary<Guid, DateOnly>(),
                [.. (planned ?? []).Select(p => new PlannedRecipe(p.Day, p.Dish.Recipe.Id))],
                new HashSet<Guid>(),
                [.. days.Select(d => new ProposalNight(d, [Sam], budget))],
                GetDayOfWeek(0),
                new HashSet<Guid>(),
                known.ToDictionary(d => d.Recipe.Id, d => (IReadOnlyList<LineFood>)d.Lines),
                monday ?? Week
            )
        );
    }

    private static ProposalVerdict CreateVerdict(Dish dish, Verdict verdict) =>
        new(dish.Recipe.Id, Sam.Id, Sam.Name, verdict);

    private static Guid?[] GetPickedRecipeIds(WeekProposal proposal) =>
        [.. proposal.Days.Select(d => d.Pick?.RecipeId)];

    [Test]
    public async Task The_tie_break_key_is_fixed_arithmetic_on_the_id_and_the_day_number()
    {
        var first = WeekTieBreak.ComputeKey(
            Guid.Parse("00000000-0000-0000-0000-000000000001"),
            new DateOnly(2026, 12, 14)
        );
        var second = WeekTieBreak.ComputeKey(
            Guid.Parse("0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0"),
            new DateOnly(2026, 12, 21)
        );

        await Assert.That(first).IsEqualTo(12527202442197079584UL);
        await Assert.That(second).IsEqualTo(4699328142459524934UL);
    }

    [Test]
    public async Task Equal_points_go_by_the_key_of_the_recipe_and_the_weeks_monday_not_by_title()
    {
        var dishes = Enumerable
            .Range(0, 12)
            .Select(i => CreatePlainDish($"Recipe {(char)('A' + i)}"))
            .ToList();

        var proposal = Propose(dishes, [GetDayOfWeek(1)]);

        var byKey = dishes
            .OrderBy(d => WeekTieBreak.ComputeKey(d.Recipe.Id, Week))
            .ThenBy(d => d.Recipe.Id)
            .Select(d => d.Recipe.Id)
            .ToArray();
        var day = proposal.Days[0];
        await Assert.That(day.Pick!.RecipeId).IsEqualTo(byKey[0]);
        await Assert
            .That(day.Alternates.Select(a => a.RecipeId))
            .IsEquivalentTo(byKey[1..3], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_same_facts_and_week_give_the_same_answer_and_another_week_draws_from_another_part_of_the_library()
    {
        var dishes = Enumerable
            .Range(0, 60)
            .Select(i => new Dish(
                new CandidateRecipe(new Guid(i + 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), $"Recipe {i:00}")
            ))
            .ToList();

        var first = Propose(dishes, [GetDayOfWeek(1), GetDayOfWeek(2)]);
        var again = Propose(dishes, [GetDayOfWeek(1), GetDayOfWeek(2)]);
        var weeks = Enumerable
            .Range(0, 8)
            .Select(w =>
                GetPickedRecipeIds(Propose(dishes, [GetDayOfWeek(1)], monday: Week.AddDays(7 * w)))
                    .Single()
            )
            .ToList();

        await Assert.That(again).IsEquivalentTo(first);
        await Assert.That(weeks.Distinct().Count()).IsGreaterThan(3);
        await Assert.That(weeks.Distinct().Count()).IsLessThan(9);
        await Assert.That(weeks.All(w => w == dishes[0].Recipe.Id)).IsFalse();
    }

    [Test]
    public async Task Meals_on_following_days_do_not_share_a_protein_group_when_another_week_costs_nothing()
    {
        var dishes = new[]
        {
            CreatePoultryDish("Roast"),
            CreatePoultryDish("Curry"),
            CreateFishDish("Bake"),
        };

        var proposal = Propose(dishes, [GetDayOfWeek(1), GetDayOfWeek(2)]);

        var picked = proposal.Days.Select(d => d.Pick!.Title).ToList();
        await Assert.That(picked).Contains("Bake");
    }

    [Test]
    public async Task A_third_meal_with_the_same_protein_group_in_a_week_loses_points()
    {
        var dishes = new[]
        {
            CreatePoultryDish("Roast"),
            CreatePoultryDish("Curry"),
            CreatePoultryDish("Wings"),
            CreateFishDish("Bake"),
            CreateFishDish("Stew"),
            CreateFishDish("Pie"),
        };

        var proposal = Propose(dishes, [GetDayOfWeek(0), GetDayOfWeek(2), GetDayOfWeek(4)]);

        var poultry = proposal.Days.Count(d => d.Pick!.Title is "Roast" or "Curry" or "Wings");
        await Assert.That(poultry).IsBetween(1, 2);
    }

    [Test]
    public async Task Two_meals_sharing_a_fresh_food_score_higher_together()
    {
        var pair = new[]
        {
            CreateGreensDish("Spinach pie", "spinach"),
            CreateGreensDish("Spinach soup", "spinach"),
        };

        var proposal = Propose(
            pair.Concat(CreateDecoyDishes(12)),
            [GetDayOfWeek(1), GetDayOfWeek(4)]
        );

        await Assert
            .That(proposal.Days.Select(d => d.Pick!.Title))
            .IsEquivalentTo(["Spinach pie", "Spinach soup"]);
    }

    [Test]
    public async Task The_bonus_for_one_pair_stops_at_three_shared_foods()
    {
        var many = new[]
        {
            CreateGreensDish("Salad", "kale", "basil", "mint", "dill", "chive"),
            CreateGreensDish("Slaw", "kale", "basil", "mint", "dill", "chive"),
        };
        var liked = new[] { CreatePlainDish("Liked one"), CreatePlainDish("Liked two") };

        var proposal = Propose(
            many.Concat(liked).Concat(CreateDecoyDishes(10)),
            [GetDayOfWeek(1), GetDayOfWeek(4)],
            verdicts: [.. liked.Select(l => CreateVerdict(l, Verdict.Liked))]
        );

        await Assert
            .That(proposal.Days.Select(d => d.Pick!.Title))
            .IsEquivalentTo(["Liked one", "Liked two"]);
    }

    [Test]
    public async Task Foods_that_are_not_fresh_earn_no_bonus_when_two_meals_share_them()
    {
        var staples = new[] { "rice", "quinoa", "barley", "oats" };
        var pair = new[] { "Rice one", "Rice two" }
            .Select(t => new Dish(
                new CandidateRecipe(Guid.NewGuid(), t),
                [.. staples.Select(f => CreateLineFood(f, FoodCategory.Grain))]
            ))
            .ToList();
        var liked = CreatePlainDish("Liked one");

        var proposal = Propose(
            pair.Append(liked).Concat(CreateDecoyDishes(10)),
            [GetDayOfWeek(1), GetDayOfWeek(4)],
            verdicts: [CreateVerdict(liked, Verdict.Liked)]
        );

        await Assert.That(proposal.Days.Select(d => d.Pick!.Title)).Contains("Liked one");
    }

    [Test]
    public async Task A_better_night_loses_to_a_better_week()
    {
        var roast = CreatePoultryDish("Roast");
        var curry = CreatePoultryDish("Curry");
        var bake = CreateFishDish("Bake");

        var proposal = Propose(
            [roast, curry, bake],
            [GetDayOfWeek(1), GetDayOfWeek(2)],
            verdicts:
            [
                CreateVerdict(roast, Verdict.Loved),
                CreateVerdict(curry, Verdict.Loved),
                CreateVerdict(bake, Verdict.Liked),
            ]
        );

        await Assert.That(proposal.Days.Select(d => d.Pick!.Title)).Contains("Bake");
    }

    [Test]
    public async Task No_recipe_is_picked_twice_even_with_variety_to_chase()
    {
        var dishes = new[]
        {
            CreatePoultryDish("Roast"),
            CreatePoultryDish("Curry"),
            CreateFishDish("Bake"),
            CreateFishDish("Stew"),
        }
            .Concat(CreateDecoyDishes(3))
            .ToList();

        var proposal = Propose(
            dishes,
            [GetDayOfWeek(0), GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3), GetDayOfWeek(4)]
        );

        await Assert.That(GetPickedRecipeIds(proposal).Distinct().Count()).IsEqualTo(5);
    }

    [Test]
    public async Task A_meal_already_planned_next_to_the_night_counts_toward_its_variety()
    {
        var planned = CreatePoultryDish("Planned roast");
        var dishes = new[]
        {
            CreatePoultryDish("Curry"),
            CreateFishDish("Bake"),
            CreateFishDish("Stew"),
            CreateFishDish("Pie"),
        };

        var proposal = Propose(dishes, [GetDayOfWeek(1)], planned: [(planned, GetDayOfWeek(2))]);

        await Assert.That(proposal.Days[0].Pick!.Title).IsNotEqualTo("Curry");
        await Assert.That(proposal.Days[0].Alternates.Select(a => a.Title)).DoesNotContain("Curry");
    }

    [Test]
    public async Task Two_meals_already_planned_make_a_third_of_the_group_lose_points()
    {
        var one = CreatePoultryDish("Planned one");
        var two = CreatePoultryDish("Planned two");
        var dishes = new[]
        {
            CreatePoultryDish("Curry"),
            CreateFishDish("Bake"),
            CreateFishDish("Stew"),
            CreateFishDish("Pie"),
        };

        var proposal = Propose(
            dishes,
            [GetDayOfWeek(2)],
            planned: [(one, GetDayOfWeek(0)), (two, GetDayOfWeek(4))]
        );

        await Assert
            .That(
                proposal
                    .Days[0]
                    .Alternates.Select(a => a.Title)
                    .Append(proposal.Days[0].Pick!.Title)
            )
            .DoesNotContain("Curry");
    }

    [Test]
    public async Task A_meal_already_planned_that_shares_a_fresh_food_pulls_a_pick_toward_it()
    {
        var planned = CreateGreensDish("Planned soup", "leek");
        var dishes = new[] { CreateGreensDish("Leek pie", "leek") }.Concat(CreateDecoyDishes(10));

        var proposal = Propose(dishes, [GetDayOfWeek(3)], planned: [(planned, GetDayOfWeek(5))]);

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Leek pie");
        await Assert.That(proposal.Days[0].Pick!.Reasons).Contains("Shares leek with Saturday");
    }

    [Test]
    public async Task Alternates_are_the_next_best_for_the_night_given_the_rest_of_the_week_and_are_not_the_other_picks()
    {
        var roast = CreatePoultryDish("Roast");
        var planned = CreatePoultryDish("Planned curry");
        var fish = new[] { CreateFishDish("Bake"), CreateFishDish("Stew"), CreateFishDish("Pie") };

        var proposal = Propose(
            fish.Append(roast),
            [GetDayOfWeek(1)],
            planned: [(planned, GetDayOfWeek(2))],
            verdicts: [CreateVerdict(roast, Verdict.Loved)]
        );

        var day = proposal.Days[0];
        await Assert
            .That(day.Alternates.Select(a => a.Title).Append(day.Pick!.Title))
            .IsEquivalentTo(["Bake", "Stew", "Pie"]);
    }

    [Test]
    public async Task A_pick_that_shares_fresh_foods_with_another_meal_says_which_and_with_what_day()
    {
        var pair = new[]
        {
            CreateGreensDish("Pie", "spinach", "basil"),
            CreateGreensDish("Soup", "spinach", "basil"),
        };

        var proposal = Propose(
            pair.Concat(CreateDecoyDishes(12)),
            [GetDayOfWeek(1), GetDayOfWeek(2)]
        );

        await Assert
            .That(proposal.Days[0].Pick!.Reasons)
            .Contains("Shares basil and spinach with Wednesday");
        await Assert
            .That(proposal.Days[1].Pick!.Reasons)
            .Contains("Shares basil and spinach with Tuesday");
    }

    [Test]
    public async Task A_pick_whose_protein_group_is_in_no_other_meal_of_the_week_says_so_and_one_whose_group_is_not()
    {
        var alone = Propose([CreatePoultryDish("Roast")], [GetDayOfWeek(1)]);
        var echoed = Propose(
            [CreatePoultryDish("Roast")],
            [GetDayOfWeek(1)],
            planned: [(CreatePoultryDish("Planned curry"), GetDayOfWeek(5))]
        );

        await Assert.That(alone.Days[0].Pick!.Reasons).Contains("No poultry yet this week");
        await Assert.That(echoed.Days[0].Pick!.Reasons).DoesNotContain("No poultry yet this week");
    }

    [Test]
    public async Task The_week_reasons_come_after_the_verdicts_and_time_and_before_how_long_since_cooked_inside_the_limit_of_three()
    {
        var soup = CreateGreensDish("Soup", "leek");
        soup = soup with { Recipe = soup.Recipe with { TotalMinutes = 20 } };
        var planned = CreateGreensDish("Planned pie", "leek");

        var proposal = Propose(
            [soup],
            [GetDayOfWeek(3)],
            planned: [(planned, GetDayOfWeek(5))],
            verdicts: [CreateVerdict(soup, Verdict.Liked)],
            budget: 30
        );

        await Assert
            .That(proposal.Days[0].Pick!.Reasons)
            .IsEquivalentTo(
                ["Sam liked it", "Ready in 20 minutes", "Shares leek with Saturday"],
                CollectionOrdering.Matching
            );
    }
}
