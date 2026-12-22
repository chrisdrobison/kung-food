using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class PreferringThePantry
{
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", null, []);

    private sealed record Dish(
        CandidateRecipe Recipe,
        IReadOnlyList<LineFood> Lines,
        int Unknown = 0
    );

    private static LineFood Food(string name, FoodCategory category = FoodCategory.Vegetable) =>
        new(Guid.NewGuid(), new Food(name, name, [], category, FoodAisle.Produce));

    private static Dish Made(string title, int unknown = 0, params string[] foods) =>
        new(new CandidateRecipe(Guid.NewGuid(), title), [.. foods.Select(f => Food(f))], unknown);

    private static Dish Needs(string title, int count) =>
        Made(title, 0, [.. Enumerable.Range(0, count).Select(i => $"{title}-{i}")]);

    private static Dish With(string title, params LineFood[] lines) =>
        new(new CandidateRecipe(Guid.NewGuid(), title), lines);

    private static ProposalVerdict Said(Dish dish, Verdict verdict) =>
        new(dish.Recipe.Id, Sam.Id, Sam.Name, verdict);

    private static WeekProposal Propose(
        IReadOnlyList<Dish> dishes,
        PantryFirst setting,
        IReadOnlyCollection<string>? onHand = null,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        IReadOnlyList<WeekPreference>? preferences = null,
        Eater? eater = null,
        IReadOnlyCollection<string>? outOfStock = null
    ) =>
        WeekProposer.Propose(
            new WeekProposalFacts(
                [.. dishes.Select(d => d.Recipe)],
                verdicts ?? [],
                new Dictionary<Guid, DateOnly>(),
                [],
                new HashSet<Guid>(),
                [new ProposalNight(Day(1), [eater ?? Sam], null)],
                Day(0),
                new HashSet<Guid>(),
                dishes.ToDictionary(d => d.Recipe.Id, d => d.Lines),
                Week,
                null,
                0,
                preferences,
                setting,
                onHand is null ? null : new HashSet<string>(onHand),
                dishes.ToDictionary(d => d.Recipe.Id, d => d.Unknown),
                outOfStock is null ? null : new HashSet<string>(outOfStock)
            )
        );

    private static string Pick(WeekProposal proposal) => proposal.Days[0].Pick!.Title;

    private static IReadOnlyList<string> Reasons(WeekProposal proposal) =>
        proposal.Days[0].Pick!.Reasons;

    [Test]
    [Repeat(12)]
    public async Task Use_the_pantry_proposes_the_recipe_that_needs_only_what_is_on_hand()
    {
        var stocked = Made("Chicken and rice", 0, "chicken", "rice");
        var fish = Made("Salmon and rice", 0, "salmon", "rice");

        var proposal = Propose([stocked, fish], PantryFirst.Some, ["chicken", "rice"]);

        await Assert.That(Pick(proposal)).IsEqualTo("Chicken and rice");
    }

    [Test]
    public async Task Avoid_the_store_puts_the_plainer_recipe_ahead_of_a_better_liked_one()
    {
        var liked = Needs("Feast", 4);
        var plain = Made("Plain");
        var verdicts = new[] { Said(liked, Verdict.Loved), Said(plain, Verdict.Tolerated) };

        var free = Propose([liked, plain], PantryFirst.Off, [], verdicts);
        var avoiding = Propose([liked, plain], PantryFirst.Most, [], verdicts);

        await Assert.That(Pick(free)).IsEqualTo("Feast");
        await Assert.That(Pick(avoiding)).IsEqualTo("Plain");
    }

    [Test]
    public async Task Use_the_pantry_costs_one_point_for_each_thing_to_buy()
    {
        var fourToBuy = Needs("Four", 4);
        var plain = Made("Plain");

        var proposal = Propose(
            [fourToBuy, plain],
            PantryFirst.Some,
            [],
            [Said(fourToBuy, Verdict.Loved), Said(plain, Verdict.Tolerated)]
        );

        await Assert.That(Pick(proposal)).IsEqualTo("Plain");
    }

    [Test]
    public async Task A_loved_recipe_with_two_things_to_buy_still_beats_a_plain_one_when_using_the_pantry()
    {
        var two = Needs("Two", 2);
        var plain = Made("Plain");

        var proposal = Propose(
            [two, plain],
            PantryFirst.Some,
            [],
            [Said(two, Verdict.Loved), Said(plain, Verdict.Tolerated)]
        );

        await Assert.That(Pick(proposal)).IsEqualTo("Two");
    }

    [Test]
    public async Task Using_the_pantry_counts_at_most_six_things_to_buy()
    {
        var seven = Needs("Seven", 7);
        var twelve = Needs("Twelve", 12);

        var proposal = Propose(
            [seven, twelve],
            PantryFirst.Some,
            [],
            [Said(seven, Verdict.Liked), Said(twelve, Verdict.Loved)]
        );

        await Assert.That(Pick(proposal)).IsEqualTo("Twelve");
    }

    [Test]
    public async Task Avoiding_the_store_counts_at_most_eight_things_to_buy()
    {
        var nine = Needs("Nine", 9);
        var fifteen = Needs("Fifteen", 15);

        var proposal = Propose(
            [nine, fifteen],
            PantryFirst.Most,
            [],
            [Said(nine, Verdict.Liked), Said(fifteen, Verdict.Loved)]
        );

        await Assert.That(Pick(proposal)).IsEqualTo("Fifteen");
    }

    [Test]
    public async Task Spices_oils_and_baking_staples_are_never_to_buy()
    {
        var seasoned = With(
            "Seasoned chicken",
            Food("chicken", FoodCategory.Poultry),
            Food("cumin", FoodCategory.Spice),
            Food("olive-oil", FoodCategory.OilOrFat),
            Food("flour", FoodCategory.BakingStaple)
        );
        var oneToBuy = With(
            "Chicken and leek",
            Food("chicken", FoodCategory.Poultry),
            Food("leek")
        );

        var proposal = Propose(
            [seasoned, oneToBuy],
            PantryFirst.Most,
            ["chicken"],
            [Said(seasoned, Verdict.Liked), Said(oneToBuy, Verdict.Loved)]
        );

        await Assert.That(Pick(proposal)).IsEqualTo("Seasoned chicken");
        await Assert.That(Reasons(proposal)).Contains("Pantry has the main foods");
    }

    [Test]
    public async Task A_staple_the_pantry_lists_as_out_is_to_buy()
    {
        var seasoned = With(
            "Seasoned chicken",
            Food("chicken", FoodCategory.Poultry),
            Food("cumin", FoodCategory.Spice)
        );

        var proposal = Propose([seasoned], PantryFirst.Most, ["chicken"], outOfStock: ["cumin"]);

        await Assert.That(Reasons(proposal)).Contains("Pantry has all but cumin");
    }

    [Test]
    public async Task A_recipe_with_an_allergen_is_not_proposed_however_well_the_pantry_fits()
    {
        var allergic = new Eater(Guid.NewGuid(), "Robin", null, [])
        {
            FoodExclusions = [new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)],
        };
        var satay = Made("Satay", 0, "peanut", "rice");
        var salad = Needs("Salad", 5);

        var proposal = Propose(
            [satay, salad],
            PantryFirst.Most,
            ["peanut", "rice"],
            eater: allergic
        );

        await Assert.That(Pick(proposal)).IsEqualTo("Salad");
        await Assert.That(proposal.Days[0].Alternates.Select(a => a.Title)).DoesNotContain("Satay");
    }

    [Test]
    public async Task A_wish_is_kept_when_the_pantry_has_none_of_what_it_needs()
    {
        var chicken = With("Roast chicken", Food("chicken", FoodCategory.Poultry));
        var fish = With(
            "Baked fish",
            [
                .. Enumerable
                    .Range(0, 8)
                    .Select(i =>
                        Food(
                            i == 0 ? "salmon" : $"side-{i}",
                            i == 0 ? FoodCategory.Seafood : FoodCategory.Vegetable
                        )
                    ),
            ]
        );
        var seafoodNight = new WeekPreference(
            PreferenceKind.Nights,
            MealKind.FromGroup(FoodCategory.Seafood),
            1
        );

        var proposal = Propose(
            [chicken, fish],
            PantryFirst.Most,
            ["chicken"],
            preferences: [seafoodNight]
        );

        await Assert.That(Pick(proposal)).IsEqualTo("Baked fish");
        await Assert.That(proposal.Preferences![0].Met).IsTrue();
    }

    [Test]
    public async Task A_pick_says_the_pantry_has_the_main_foods_when_nothing_is_to_buy()
    {
        var dish = Made("Chicken and rice", 0, "chicken", "rice");

        var proposal = Propose([dish], PantryFirst.Some, ["chicken", "rice"]);

        await Assert.That(Reasons(proposal)).Contains("Pantry has the main foods");
    }

    [Test]
    public async Task A_pick_says_what_is_missing_when_one_or_two_foods_are_to_buy()
    {
        var one = Made("Chicken and leek", 0, "chicken", "leek");
        var two = Made("Chicken, leek and rice", 0, "chicken", "leek", "rice");

        var pickedOne = Propose([one], PantryFirst.Some, ["chicken"]);
        var pickedTwo = Propose([two], PantryFirst.Some, ["chicken"]);

        await Assert.That(Reasons(pickedOne)).Contains("Pantry has all but leek");
        await Assert.That(Reasons(pickedTwo)).Contains("Pantry has all but leek and rice");
    }

    [Test]
    public async Task A_pick_says_nothing_of_the_pantry_when_three_foods_are_to_buy_or_none_is_on_hand()
    {
        var three = Made("Stew", 0, "chicken", "leek", "rice", "carrot");
        var bare = Made("Bare", 0, "leek");

        var pickedThree = Propose([three], PantryFirst.Most, ["chicken"]);
        var pickedBare = Propose([bare], PantryFirst.Most, []);

        await Assert.That(Reasons(pickedThree).Any(r => r.StartsWith("Pantry"))).IsFalse();
        await Assert.That(Reasons(pickedBare).Any(r => r.StartsWith("Pantry"))).IsFalse();
    }

    [Test]
    public async Task A_line_the_catalogue_does_not_know_counts_as_one_to_buy_and_ends_the_phrase()
    {
        var known = Made("Known", 0, "chicken");
        var unknown = Made("Unknown", 4, "chicken");

        var plainer = Propose(
            [unknown, known],
            PantryFirst.Some,
            ["chicken"],
            [Said(unknown, Verdict.Loved), Said(known, Verdict.Tolerated)]
        );
        var alone = Propose([unknown], PantryFirst.Some, ["chicken"]);

        await Assert.That(Pick(plainer)).IsEqualTo("Known");
        await Assert.That(Reasons(alone).Any(r => r.StartsWith("Pantry"))).IsFalse();
    }

    [Test]
    public async Task Shop_freely_ignores_the_pantry_and_says_nothing_of_it()
    {
        var feast = Needs("Feast", 4);
        var plain = Made("Plain");
        var verdicts = new[] { Said(feast, Verdict.Loved), Said(plain, Verdict.Tolerated) };

        var without = Propose([feast, plain], PantryFirst.Off, null, verdicts);
        var given = Propose([feast, plain], PantryFirst.Off, ["Plain-0", "Plain-1"], verdicts);

        await Assert.That(Pick(given)).IsEqualTo(Pick(without));
        await Assert.That(Reasons(given)).IsEquivalentTo(Reasons(without));
        await Assert.That(Reasons(given).Any(r => r.StartsWith("Pantry"))).IsFalse();
    }

    [Test]
    public async Task The_same_facts_give_the_same_answer()
    {
        var dishes = Enumerable.Range(0, 8).Select(i => Needs($"Dish {i}", i)).ToList();

        var first = Propose(dishes, PantryFirst.Most, ["Dish 3-0"]);
        var second = Propose(dishes, PantryFirst.Most, ["Dish 3-0"]);

        await Assert.That(Pick(second)).IsEqualTo(Pick(first));
        await Assert.That(Reasons(second)).IsEquivalentTo(Reasons(first));
        await Assert
            .That(second.Days[0].Alternates.Select(a => a.Title))
            .IsEquivalentTo(first.Days[0].Alternates.Select(a => a.Title));
    }
}
