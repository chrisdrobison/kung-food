using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class ReadingWishesForTheWeek
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("spinach", "Spinach", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("mushroom", "Mushroom", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("coconut-milk", "Coconut milk", [], FoodCategory.Dairy, FoodAisle.Produce),
    ]);

    private static readonly string[] Tags = ["Soup", "Slow Cooker"];
    private static readonly DateOnly[] Days =
    [
        GetDayOfWeek(0),
        GetDayOfWeek(1),
        GetDayOfWeek(2),
        GetDayOfWeek(3),
        GetDayOfWeek(4),
    ];

    private static WishItem CreateWishItem(
        string kind,
        string source = "the wish",
        string? tag = null,
        string? group = null,
        bool? meatless = null,
        int? min = null,
        int? max = null,
        string? day = null,
        string? food = null,
        int? minutes = null
    ) => new(kind, source, tag, group, meatless, min, max, day, food, minutes);

    private static WeekWishes Read(
        string text,
        IReadOnlyList<WishItem> items,
        params string[] notUnderstood
    ) =>
        WeekWishReading.Read(
            text,
            new WeekWishesAnswer(items, notUnderstood),
            Tags,
            Days,
            Catalogue
        );

    [Test]
    public async Task Every_kind_a_model_may_return_becomes_a_preference_or_a_night_limit()
    {
        var wishes = Read(
            "two soup nights, meatless on Tuesday, use spinach, no mushroom, Friday in 30 minutes",
            [
                CreateWishItem("nights", tag: "Soup", min: 2),
                CreateWishItem("day", meatless: true, day: "Tuesday"),
                CreateWishItem("use-food", food: "spinach"),
                CreateWishItem("avoid-food", food: "Mushrooms"),
                CreateWishItem("night-minutes", day: "Friday", minutes: 30),
            ]
        );

        await Assert
            .That(wishes.Preferences)
            .IsEquivalentTo([
                new WeekPreference(PreferenceKind.Nights, MealKind.FromTag("Soup"), 2),
                new WeekPreference(PreferenceKind.Day, MealKind.Meatless, Day: GetDayOfWeek(1)),
                new WeekPreference(PreferenceKind.UseFood, FoodId: "spinach", FoodName: "Spinach"),
                new WeekPreference(
                    PreferenceKind.AvoidFood,
                    FoodId: "mushroom",
                    FoodName: "Mushroom"
                ),
            ]);
        await Assert
            .That(wishes.NightLimits)
            .IsEquivalentTo([new WishNightLimit(GetDayOfWeek(4), 30)]);
        await Assert.That(wishes.NotUnderstood).IsEmpty();
        await Assert.That(wishes.Contradictions).IsEmpty();
    }

    [Test]
    public async Task A_tag_is_found_by_its_key_and_takes_the_households_spelling()
    {
        var wishes = Read(
            "a slow cooker night",
            [CreateWishItem("nights", tag: "slow  cooker", min: 1)]
        );

        await Assert
            .That(wishes.Preferences.Single().Meal)
            .IsEqualTo(MealKind.FromTag("Slow Cooker"));
    }

    [Test]
    public async Task A_protein_group_may_be_named_in_the_plural()
    {
        var wishes = Read(
            "seafood and eggs",
            [
                CreateWishItem("nights", group: "seafood", min: 1),
                CreateWishItem("nights", group: "Eggs", max: 2),
            ]
        );

        await Assert
            .That(wishes.Preferences.Select(p => p.Meal!))
            .IsEquivalentTo([
                MealKind.FromGroup(FoodCategory.Seafood),
                MealKind.FromGroup(FoodCategory.Egg),
            ]);
    }

    [Test]
    public async Task An_item_the_rules_refuse_is_left_out_and_its_words_are_given_back()
    {
        var text =
            "a pizza night, three to one soups, spaghetti on Sunday, a stew in 3 minutes, soup but no tag";
        var wishes = Read(
            text,
            [
                CreateWishItem("nights", "a pizza night", tag: "Pizza", min: 1),
                CreateWishItem("nights", "three to one soups", tag: "Soup", min: 3, max: 1),
                CreateWishItem("day", "spaghetti on Sunday", tag: "Soup", day: "Sunday"),
                CreateWishItem("night-minutes", "a stew in 3 minutes", day: "Monday", minutes: 3),
                CreateWishItem("nights", "soup but no tag", min: 1),
            ]
        );

        await Assert.That(wishes.Preferences).IsEmpty();
        await Assert.That(wishes.NightLimits).IsEmpty();
        await Assert
            .That(wishes.NotUnderstood)
            .IsEquivalentTo([
                "a pizza night",
                "three to one soups",
                "spaghetti on Sunday",
                "a stew in 3 minutes",
                "soup but no tag",
            ]);
    }

    [Test]
    public async Task An_item_that_misses_a_field_its_kind_needs_or_names_two_kinds_of_meal_is_left_out()
    {
        var text = "a night, soup and fish, on a day, use it, no minutes";
        var wishes = Read(
            text,
            [
                CreateWishItem("nights", "a night"),
                CreateWishItem("nights", "soup and fish", tag: "Soup", group: "Seafood", min: 1),
                CreateWishItem("day", "on a day", tag: "Soup"),
                CreateWishItem("use-food", "use it"),
                CreateWishItem("night-minutes", "no minutes", day: "Monday"),
                CreateWishItem("something-else", "something else"),
            ]
        );

        await Assert.That(wishes.Preferences).IsEmpty();
        await Assert.That(wishes.NightLimits).IsEmpty();
        await Assert.That(wishes.NotUnderstood).Count().IsEqualTo(5);
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_or_is_in_doubt_about_is_left_out()
    {
        var wishes = Read(
            "use dragonfruit, no coconut",
            [
                CreateWishItem("use-food", "use dragonfruit", food: "dragonfruit"),
                CreateWishItem("avoid-food", "no coconut", food: "coconut"),
            ]
        );

        await Assert.That(wishes.Preferences).IsEmpty();
        await Assert.That(wishes.NotUnderstood).IsEquivalentTo(["use dragonfruit", "no coconut"]);
    }

    [Test]
    public async Task A_day_that_is_not_one_of_the_days_is_left_out()
    {
        var wishes = Read(
            "soup on Saturday",
            [CreateWishItem("day", "soup on Saturday", tag: "Soup", day: "Saturday")]
        );

        await Assert.That(wishes.Preferences).IsEmpty();
        await Assert.That(wishes.NotUnderstood).IsEquivalentTo(["soup on Saturday"]);
    }

    [Test]
    public async Task Parts_the_model_could_not_place_are_given_back_only_when_they_are_the_members_own_words()
    {
        var wishes = Read(
            "Ben is allergic to nuts. Cheap meals please.",
            [],
            "Ben is allergic to nuts.",
            "cheap meals",
            "Safe for Ben's allergy"
        );

        await Assert
            .That(wishes.NotUnderstood)
            .IsEquivalentTo(["Ben is allergic to nuts.", "cheap meals"]);
    }

    [Test]
    public async Task At_most_twelve_preferences_are_kept_and_the_rest_are_given_back()
    {
        var items = Enumerable
            .Range(0, 13)
            .Select(i =>
                CreateWishItem(
                    "nights",
                    $"w{i}",
                    tag: i < 7 ? "Soup" : "Slow Cooker",
                    min: i < 7 ? i + 1 : i - 6
                )
            )
            .ToList();
        var wishes = Read(string.Join(' ', items.Select(i => i.Source)), items);

        await Assert.That(wishes.Preferences.Count).IsEqualTo(WeekPreferenceRules.Max);
        await Assert.That(wishes.NotUnderstood).IsEquivalentTo(["w12"]);
    }

    [Test]
    public async Task A_second_limit_for_a_night_is_given_back_and_a_repeated_wish_is_kept_once()
    {
        var wishes = Read(
            "soup, soup, Monday 30, Monday 45",
            [
                CreateWishItem("nights", "soup", tag: "Soup", min: 1),
                CreateWishItem("nights", "soup", tag: "soup", min: 1),
                CreateWishItem("night-minutes", "Monday 30", day: "Monday", minutes: 30),
                CreateWishItem("night-minutes", "Monday 45", day: "Monday", minutes: 45),
            ]
        );

        await Assert.That(wishes.Preferences.Count).IsEqualTo(1);
        await Assert
            .That(wishes.NightLimits)
            .IsEquivalentTo([new WishNightLimit(GetDayOfWeek(0), 30)]);
        await Assert.That(wishes.NotUnderstood).IsEquivalentTo(["Monday 45"]);
    }

    [Test]
    public async Task Two_different_kinds_asked_for_one_day_are_flagged()
    {
        var wishes = Read(
            "soup and meatless on Monday",
            [
                CreateWishItem("day", tag: "Soup", day: "Monday"),
                CreateWishItem("day", meatless: true, day: "Monday"),
                CreateWishItem("day", tag: "Soup", day: "Tuesday"),
            ]
        );

        await Assert
            .That(wishes.Contradictions)
            .IsEquivalentTo([new WishContradiction(WishContradictionKind.SameDay, [0, 1])]);
    }

    [Test]
    public async Task The_same_food_to_use_and_to_avoid_is_flagged()
    {
        var wishes = Read(
            "spinach yes, spinach no",
            [
                CreateWishItem("use-food", food: "spinach"),
                CreateWishItem("avoid-food", food: "Spinach"),
            ]
        );

        await Assert
            .That(wishes.Contradictions)
            .IsEquivalentTo([new WishContradiction(WishContradictionKind.FoodBoth, [0, 1])]);
    }

    [Test]
    public async Task Minimums_that_together_exceed_the_nights_of_the_week_are_flagged()
    {
        var wishes = Read(
            "so many",
            [
                CreateWishItem("nights", tag: "Soup", min: 4),
                CreateWishItem("nights", group: "Seafood", min: 3),
                CreateWishItem("nights", group: "Egg", min: 1),
            ]
        );

        await Assert
            .That(wishes.Contradictions)
            .IsEquivalentTo([
                new WishContradiction(WishContradictionKind.TooManyNights, [0, 1, 2]),
            ]);
    }

    [Test]
    public async Task A_minimum_above_a_maximum_of_the_same_kind_is_flagged()
    {
        var wishes = Read(
            "three soups, at most one soup",
            [
                CreateWishItem("nights", tag: "Soup", min: 3),
                CreateWishItem("nights", tag: "Soup", max: 1),
            ]
        );

        await Assert
            .That(wishes.Contradictions)
            .IsEquivalentTo([new WishContradiction(WishContradictionKind.MinAboveMax, [0, 1])]);
    }

    [Test]
    public async Task Wishes_that_agree_are_not_flagged()
    {
        var wishes = Read(
            "soup",
            [
                CreateWishItem("nights", tag: "Soup", min: 1, max: 2),
                CreateWishItem("day", tag: "Soup", day: "Monday"),
                CreateWishItem("use-food", food: "spinach"),
                CreateWishItem("avoid-food", food: "mushroom"),
            ]
        );

        await Assert.That(wishes.Contradictions).IsEmpty();
    }

    [Test]
    [Arguments(null, false)]
    [Arguments("", false)]
    [Arguments("   ", false)]
    [Arguments("soup", true)]
    public async Task Blank_wish_text_does_not_fit(string? text, bool fits) =>
        await Assert.That(WeekWishReading.TextFits(text)).IsEqualTo(fits);

    [Test]
    public async Task Wish_text_fits_up_to_five_hundred_characters()
    {
        await Assert.That(WeekWishReading.TextFits(new string('a', 500))).IsTrue();
        await Assert.That(WeekWishReading.TextFits(new string('a', 501))).IsFalse();
    }
}
