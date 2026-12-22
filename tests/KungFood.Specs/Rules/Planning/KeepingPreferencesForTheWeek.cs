using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class KeepingPreferencesForTheWeek
{
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", null, []);

    private sealed record Dish(CandidateRecipe Recipe, params LineFood[] Lines);

    private static LineFood Food(string name, FoodCategory category) =>
        new(Guid.NewGuid(), new Food(name, name, [], category, FoodAisle.Produce));

    private static Dish Soup(string title, int? minutes = null, params LineFood[] lines) =>
        new(new CandidateRecipe(Guid.NewGuid(), title, minutes, ["Soup"]), lines);

    private static Dish Chicken(string title) =>
        new(new CandidateRecipe(Guid.NewGuid(), title), Food("chicken", FoodCategory.Poultry));

    private static Dish Salmon(string title) =>
        new(new CandidateRecipe(Guid.NewGuid(), title), Food("salmon", FoodCategory.Seafood));

    private static Dish Veg(string title, params string[] foods) =>
        new(
            new CandidateRecipe(Guid.NewGuid(), title),
            [.. foods.Select(f => Food(f, FoodCategory.Vegetable))]
        );

    private static ProposalVerdict Said(Dish dish, Verdict verdict) =>
        new(dish.Recipe.Id, Sam.Id, Sam.Name, verdict);

    private static IEnumerable<ProposalVerdict> AllSaid(
        IEnumerable<Dish> dishes,
        Verdict verdict
    ) => dishes.Select(d => Said(d, verdict));

    private static WeekPreference Nights(MealKind kind, int min, int? max = null) =>
        new(PreferenceKind.Nights, kind, min, max);

    private static WeekPreference OnDay(int day, MealKind kind) =>
        new(PreferenceKind.Day, kind, Day: Day(day));

    private static WeekPreference Use(string food) =>
        new(PreferenceKind.UseFood, FoodId: food, FoodName: food);

    private static WeekPreference Avoid(string food) =>
        new(PreferenceKind.AvoidFood, FoodId: food, FoodName: food);

    private static readonly MealKind SoupKind = MealKind.FromTag("soup");

    private static WeekProposal Propose(
        IEnumerable<Dish> dishes,
        IReadOnlyList<WeekPreference> preferences,
        int days = 1,
        IEnumerable<ProposalVerdict>? verdicts = null,
        IReadOnlyList<Dish>? planned = null,
        IReadOnlyList<(Dish Dish, int Day)>? kept = null,
        Eater? eater = null,
        int? budget = null
    )
    {
        var all = dishes.ToList();
        var known = all.Concat(planned ?? []).Concat((kept ?? []).Select(k => k.Dish)).ToList();
        var eating = eater ?? Sam;
        return WeekProposer.Propose(
            new WeekProposalFacts(
                [.. known.Select(d => d.Recipe)],
                [.. verdicts ?? []],
                new Dictionary<Guid, DateOnly>(),
                [.. (planned ?? []).Select(p => new PlannedRecipe(Day(0), p.Recipe.Id))],
                new HashSet<Guid>(),
                [
                    .. Enumerable
                        .Range(1, days)
                        .Select(d => new ProposalNight(Day(d), [eating], budget)),
                ],
                Day(0),
                new HashSet<Guid>(),
                known.ToDictionary(d => d.Recipe.Id, d => (IReadOnlyList<LineFood>)d.Lines),
                Week,
                [.. (kept ?? []).Select(k => new LockedPick(Day(k.Day), k.Dish.Recipe.Id))],
                0,
                preferences
            )
        );
    }

    private static List<Dish> Library(int loved) =>
        [.. Enumerable.Range(0, loved).Select(i => Veg($"Plain {i}", $"veg-{i}"))];

    [Test]
    public async Task A_minimum_is_met_by_a_recipe_far_outside_the_best_forty()
    {
        var library = Library(60);
        var soup = Soup("Tomato soup");
        var verdicts = AllSaid(library, Verdict.Loved).Append(Said(soup, Verdict.Refused));

        var without = Propose([.. library, soup], [], verdicts: verdicts.ToList());
        var asked = Propose([.. library, soup], [Nights(SoupKind, 1)], verdicts: verdicts.ToList());

        await Assert.That(without.Days[0].Pick!.Title).IsNotEqualTo("Tomato soup");
        await Assert.That(asked.Days[0].Pick!.Title).IsEqualTo("Tomato soup");
        await Assert.That(asked.Preferences![0].Met).IsTrue();
        await Assert.That(asked.Preferences![0].Found).IsEqualTo(1);
    }

    [Test]
    public async Task A_maximum_of_none_keeps_the_kind_out_of_picks_and_alternates()
    {
        var soups = Enumerable.Range(0, 4).Select(i => Soup($"Soup {i}")).ToList();
        var library = Library(6);
        var verdicts = AllSaid(soups, Verdict.Loved).Concat(AllSaid(library, Verdict.Tolerated));

        var proposal = Propose(
            [.. soups, .. library],
            [Nights(SoupKind, 0, 0)],
            days: 2,
            verdicts: verdicts.ToList()
        );

        var titles = proposal
            .Days.SelectMany(d => d.Alternates.Append(d.Pick!))
            .Select(r => r.Title);
        await Assert.That(titles.Any(t => t.StartsWith("Soup"))).IsFalse();
        await Assert.That(proposal.Preferences![0].Met).IsTrue();
        await Assert.That(proposal.Preferences![0].Found).IsEqualTo(0);
    }

    [Test]
    public async Task A_day_preference_picks_the_kind_on_that_day_only()
    {
        var chickens = Enumerable.Range(0, 3).Select(i => Chicken($"Chicken {i}")).ToList();
        var fish = Salmon("Baked salmon");
        var verdicts = AllSaid(chickens, Verdict.Loved).Append(Said(fish, Verdict.Tolerated));

        var proposal = Propose(
            [.. chickens, fish],
            [OnDay(2, MealKind.FromGroup(FoodCategory.Seafood))],
            days: 3,
            verdicts: verdicts.ToList()
        );

        await Assert.That(proposal.Days[1].Pick!.Title).IsEqualTo("Baked salmon");
        await Assert.That(proposal.Days[0].Pick!.Title).StartsWith("Chicken");
        await Assert.That(proposal.Preferences![0].Met).IsTrue();
    }

    [Test]
    public async Task Alternates_of_a_day_that_asked_for_a_kind_keep_it_where_a_recipe_allows()
    {
        var fish = Enumerable.Range(0, 3).Select(i => Salmon($"Salmon {i}")).ToList();
        var library = Library(8);
        var verdicts = AllSaid(library, Verdict.Loved).Concat(AllSaid(fish, Verdict.Tolerated));

        var proposal = Propose(
            [.. fish, .. library],
            [OnDay(1, MealKind.FromGroup(FoodCategory.Seafood))],
            verdicts: verdicts.ToList()
        );

        var day = proposal.Days[0];
        await Assert.That(day.Pick!.Title).StartsWith("Salmon");
        await Assert
            .That(day.Alternates.Select(a => a.Title).All(t => t.StartsWith("Salmon")))
            .IsTrue();
    }

    [Test]
    public async Task Planned_meals_and_kept_picks_count_toward_a_nights_preference()
    {
        var plannedSoup = Soup("Planned soup");
        var keptSoup = Soup("Kept soup");
        var spare = Soup("Spare soup");
        var library = Library(5);
        var verdicts = AllSaid(library, Verdict.Tolerated).Append(Said(spare, Verdict.Refused));

        var plan = Propose(
            [spare, .. library],
            [Nights(SoupKind, 1)],
            verdicts: verdicts.ToList(),
            planned: [plannedSoup]
        );
        var keep = Propose(
            [spare, .. library],
            [Nights(SoupKind, 1)],
            days: 2,
            verdicts: verdicts.ToList(),
            kept: [(keptSoup, 1)]
        );

        await Assert.That(plan.Days[0].Pick!.Title).IsNotEqualTo("Spare soup");
        await Assert.That(plan.Preferences![0].Found).IsEqualTo(1);
        await Assert.That(keep.Days[1].Pick!.Title).IsNotEqualTo("Spare soup");
        await Assert.That(keep.Preferences![0].Found).IsEqualTo(1);
        await Assert.That(keep.Preferences![0].Met).IsTrue();
    }

    [Test]
    public async Task A_preference_never_overrides_an_allergy_or_a_time_limit()
    {
        var allergic = new Eater(Guid.NewGuid(), "Sam", null, [])
        {
            FoodExclusions = [new("peanut", FoodExclusionKind.Allergy)],
        };
        var nutty = Soup("Peanut soup", 20, Food("peanut", FoodCategory.Legume));
        var slow = Soup("Slow soup", 120);
        var library = Library(3);

        var allergy = Propose([nutty, .. library], [Nights(SoupKind, 1)], eater: allergic);
        var time = Propose([slow, .. library], [Nights(SoupKind, 1)], budget: 30);

        await Assert.That(allergy.Days[0].Pick!.Title).IsNotEqualTo("Peanut soup");
        await Assert.That(allergy.Preferences![0].Met).IsFalse();
        await Assert.That(time.Days[0].Pick!.Title).IsNotEqualTo("Slow soup");
        await Assert.That(time.Preferences![0].Met).IsFalse();
    }

    [Test]
    public async Task Meatless_means_no_meat_poultry_or_seafood_among_the_matched_lines()
    {
        var meaty = Enumerable.Range(0, 4).Select(i => Chicken($"Chicken {i}")).ToList();
        var greens = Enumerable.Range(0, 2).Select(i => Veg($"Greens {i}", "kale")).ToList();
        var beans = new Dish(
            new CandidateRecipe(Guid.NewGuid(), "Beans"),
            Food("beans", FoodCategory.Legume)
        );
        var verdicts = AllSaid(meaty, Verdict.Loved)
            .Concat(AllSaid([.. greens, beans], Verdict.Tolerated));

        var proposal = Propose(
            [.. meaty, .. greens, beans],
            [Nights(MealKind.Meatless, 2)],
            days: 3,
            verdicts: verdicts.ToList()
        );

        var meatless = proposal.Days.Count(d => !d.Pick!.Title.StartsWith("Chicken"));
        await Assert.That(meatless).IsGreaterThanOrEqualTo(2);
        await Assert.That(proposal.Preferences![0].Met).IsTrue();
    }

    [Test]
    public async Task A_use_food_preference_prefers_a_recipe_with_that_food_once_however_many_foods_match()
    {
        var plain = Enumerable.Range(0, 6).Select(i => Veg($"Plain {i}", "leek")).ToList();
        var spinach = Veg("Spinach pie", "spinach", "spinach-stems");
        var verdicts = AllSaid(plain, Verdict.Liked).Append(Said(spinach, Verdict.Tolerated));

        var without = Propose([.. plain, spinach], [], verdicts: verdicts.ToList());
        var asked = Propose(
            [.. plain, spinach],
            [Use("spinach"), Use("spinach-stems")],
            verdicts: verdicts.ToList()
        );

        await Assert.That(without.Days[0].Pick!.Title).IsNotEqualTo("Spinach pie");
        await Assert.That(asked.Days[0].Pick!.Title).IsEqualTo("Spinach pie");
        await Assert.That(asked.Preferences!.Select(p => p.Met)).IsEquivalentTo([true, true]);
    }

    [Test]
    public async Task An_avoided_food_removes_a_recipe_from_every_pick_and_alternate()
    {
        var mushroom = Enumerable
            .Range(0, 3)
            .Select(i => Veg($"Mushroom {i}", "mushroom"))
            .ToList();
        var plain = Library(5);
        var verdicts = AllSaid(mushroom, Verdict.Loved).Concat(AllSaid(plain, Verdict.Tolerated));

        var without = Propose([.. mushroom, .. plain], [], days: 2, verdicts: verdicts.ToList());
        var asked = Propose(
            [.. mushroom, .. plain],
            [Avoid("mushroom")],
            days: 2,
            verdicts: verdicts.ToList()
        );

        string[] Titles(WeekProposal p) =>
            [.. p.Days.SelectMany(d => d.Alternates.Append(d.Pick!)).Select(r => r.Title)];
        await Assert.That(Titles(without).Any(t => t.StartsWith("Mushroom"))).IsTrue();
        await Assert.That(Titles(asked).Any(t => t.StartsWith("Mushroom"))).IsFalse();
        await Assert.That(asked.Preferences![0].Met).IsTrue();
    }

    [Test]
    public async Task A_preference_nothing_can_meet_comes_back_not_met_with_the_week_still_proposed()
    {
        var soup = Soup("Only soup");
        var library = Library(4);

        var proposal = Propose([soup, .. library], [Nights(SoupKind, 3)], days: 2);

        await Assert.That(proposal.Days.All(d => d.Pick is not null)).IsTrue();
        await Assert.That(proposal.Preferences![0].Met).IsFalse();
        await Assert.That(proposal.Preferences![0].Found).IsEqualTo(1);
    }

    [Test]
    public async Task A_pick_that_earned_preference_points_says_so_first_among_its_reasons()
    {
        var soup = Soup("Tomato soup");
        var fish = Salmon("Baked salmon");
        var greens = Veg("Spinach pie", "spinach");
        var plain = Library(4);
        var verdicts = AllSaid(plain, Verdict.Tolerated);

        var proposal = Propose(
            [soup, fish, greens, .. plain],
            [
                Nights(SoupKind, 1),
                OnDay(2, MealKind.FromGroup(FoodCategory.Seafood)),
                Use("spinach"),
            ],
            days: 3,
            verdicts: verdicts.Append(Said(soup, Verdict.Loved)).ToList()
        );

        var reasons = proposal.Days.ToDictionary(d => d.Pick!.Title, d => d.Pick!.Reasons);
        await Assert.That(reasons["Tomato soup"][0]).IsEqualTo("You asked for soup");
        await Assert.That(reasons["Baked salmon"][0]).IsEqualTo("You asked for seafood");
        await Assert.That(reasons["Spinach pie"][0]).IsEqualTo("Uses the spinach you asked for");
        await Assert.That(reasons.Values.All(r => r.Count <= WeekProposalReasons.Max)).IsTrue();
    }

    [Test]
    public async Task The_reason_for_a_meatless_pick_and_a_group_are_worded_for_people()
    {
        await Assert
            .That(WeekProposalReasons.DescribePreference(Nights(MealKind.Meatless, 1)))
            .IsEqualTo("You asked for a meatless meal");
        await Assert
            .That(
                WeekProposalReasons.DescribePreference(Nights(MealKind.FromTag("Slow Cooker"), 1))
            )
            .IsEqualTo("You asked for slow cooker");
        await Assert
            .That(
                WeekProposalReasons.DescribePreference(
                    Nights(MealKind.FromGroup(FoodCategory.Legume), 1)
                )
            )
            .IsEqualTo("You asked for legumes");
    }

    [Test]
    public async Task The_same_request_twice_gives_the_same_week()
    {
        var dishes = Enumerable
            .Range(0, 70)
            .Select(i => i % 9 == 0 ? Soup($"Soup {i}") : Veg($"Plain {i}", $"veg-{i % 5}"))
            .ToList();
        WeekPreference[] preferences = [Nights(SoupKind, 2, 3), Use("veg-1"), Avoid("veg-2")];

        var first = Propose(dishes, preferences, days: 5);
        var again = Propose(dishes, preferences, days: 5);

        await Assert.That(again).IsEquivalentTo(first);
        await Assert.That(first.Preferences![0].Met).IsTrue();
    }

    [Test]
    public async Task Preferences_are_refused_when_there_are_too_many_or_the_shape_or_counts_are_wrong()
    {
        DateOnly[] days = [Day(1), Day(2)];
        var twelve = Enumerable.Repeat(Use("leek"), 12).ToList();

        await Assert.That(WeekPreferenceRules.FindProblem(twelve, days, [])).IsNull();
        await Assert
            .That(WeekPreferenceRules.FindProblem([.. twelve, Use("leek")], days, []))
            .IsEqualTo(PreferenceProblem.TooMany);
        await Assert
            .That(WeekPreferenceRules.FindProblem([new(PreferenceKind.Nights)], days, []))
            .IsEqualTo(PreferenceProblem.Shape);
        await Assert
            .That(WeekPreferenceRules.FindProblem([new(PreferenceKind.UseFood)], days, []))
            .IsEqualTo(PreferenceProblem.Shape);
        await Assert
            .That(WeekPreferenceRules.FindProblem([Nights(SoupKind, 8)], days, []))
            .IsEqualTo(PreferenceProblem.Counts);
        await Assert
            .That(WeekPreferenceRules.FindProblem([Nights(SoupKind, 2, 1)], days, []))
            .IsEqualTo(PreferenceProblem.Counts);
        await Assert
            .That(WeekPreferenceRules.FindProblem([Nights(SoupKind, 0, 0)], days, []))
            .IsNull();
    }

    [Test]
    public async Task A_day_preference_must_name_a_day_being_proposed_for_that_has_no_kept_pick()
    {
        DateOnly[] days = [Day(1), Day(2)];

        await Assert
            .That(WeekPreferenceRules.FindProblem([OnDay(1, MealKind.Meatless)], days, [Day(2)]))
            .IsNull();
        await Assert
            .That(WeekPreferenceRules.FindProblem([OnDay(2, MealKind.Meatless)], days, [Day(2)]))
            .IsEqualTo(PreferenceProblem.DayKept);
        await Assert
            .That(WeekPreferenceRules.FindProblem([OnDay(5, MealKind.Meatless)], days, []))
            .IsEqualTo(PreferenceProblem.DayNotProposed);
    }
}
