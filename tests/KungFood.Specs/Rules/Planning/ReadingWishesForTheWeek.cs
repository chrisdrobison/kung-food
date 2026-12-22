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
    private static readonly DateOnly[] Days = [Day(0), Day(1), Day(2), Day(3), Day(4)];

    private static WishItem Item(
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
                Item("nights", tag: "Soup", min: 2),
                Item("day", meatless: true, day: "Tuesday"),
                Item("use-food", food: "spinach"),
                Item("avoid-food", food: "Mushrooms"),
                Item("night-minutes", day: "Friday", minutes: 30),
            ]
        );

        await Assert
            .That(wishes.Preferences)
            .IsEquivalentTo([
                new WeekPreference(PreferenceKind.Nights, MealKind.FromTag("Soup"), 2),
                new WeekPreference(PreferenceKind.Day, MealKind.Meatless, Day: Day(1)),
                new WeekPreference(PreferenceKind.UseFood, FoodId: "spinach", FoodName: "Spinach"),
                new WeekPreference(
                    PreferenceKind.AvoidFood,
                    FoodId: "mushroom",
                    FoodName: "Mushroom"
                ),
            ]);
        await Assert.That(wishes.NightLimits).IsEquivalentTo([new WishNightLimit(Day(4), 30)]);
        await Assert.That(wishes.NotUnderstood).IsEmpty();
        await Assert.That(wishes.Contradictions).IsEmpty();
    }

    [Test]
    public async Task A_tag_is_found_by_its_key_and_takes_the_households_spelling()
    {
        var wishes = Read("a slow cooker night", [Item("nights", tag: "slow  cooker", min: 1)]);

        await Assert
            .That(wishes.Preferences.Single().Meal)
            .IsEqualTo(MealKind.FromTag("Slow Cooker"));
    }

    [Test]
    public async Task A_protein_group_may_be_named_in_the_plural()
    {
        var wishes = Read(
            "seafood and eggs",
            [Item("nights", group: "seafood", min: 1), Item("nights", group: "Eggs", max: 2)]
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
                Item("nights", "a pizza night", tag: "Pizza", min: 1),
                Item("nights", "three to one soups", tag: "Soup", min: 3, max: 1),
                Item("day", "spaghetti on Sunday", tag: "Soup", day: "Sunday"),
                Item("night-minutes", "a stew in 3 minutes", day: "Monday", minutes: 3),
                Item("nights", "soup but no tag", min: 1),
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
                Item("nights", "a night"),
                Item("nights", "soup and fish", tag: "Soup", group: "Seafood", min: 1),
                Item("day", "on a day", tag: "Soup"),
                Item("use-food", "use it"),
                Item("night-minutes", "no minutes", day: "Monday"),
                Item("something-else", "something else"),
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
                Item("use-food", "use dragonfruit", food: "dragonfruit"),
                Item("avoid-food", "no coconut", food: "coconut"),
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
            [Item("day", "soup on Saturday", tag: "Soup", day: "Saturday")]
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
                Item(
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
                Item("nights", "soup", tag: "Soup", min: 1),
                Item("nights", "soup", tag: "soup", min: 1),
                Item("night-minutes", "Monday 30", day: "Monday", minutes: 30),
                Item("night-minutes", "Monday 45", day: "Monday", minutes: 45),
            ]
        );

        await Assert.That(wishes.Preferences.Count).IsEqualTo(1);
        await Assert.That(wishes.NightLimits).IsEquivalentTo([new WishNightLimit(Day(0), 30)]);
        await Assert.That(wishes.NotUnderstood).IsEquivalentTo(["Monday 45"]);
    }

    [Test]
    public async Task Two_different_kinds_asked_for_one_day_are_flagged()
    {
        var wishes = Read(
            "soup and meatless on Monday",
            [
                Item("day", tag: "Soup", day: "Monday"),
                Item("day", meatless: true, day: "Monday"),
                Item("day", tag: "Soup", day: "Tuesday"),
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
            [Item("use-food", food: "spinach"), Item("avoid-food", food: "Spinach")]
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
                Item("nights", tag: "Soup", min: 4),
                Item("nights", group: "Seafood", min: 3),
                Item("nights", group: "Egg", min: 1),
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
            [Item("nights", tag: "Soup", min: 3), Item("nights", tag: "Soup", max: 1)]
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
                Item("nights", tag: "Soup", min: 1, max: 2),
                Item("day", tag: "Soup", day: "Monday"),
                Item("use-food", food: "spinach"),
                Item("avoid-food", food: "mushroom"),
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
