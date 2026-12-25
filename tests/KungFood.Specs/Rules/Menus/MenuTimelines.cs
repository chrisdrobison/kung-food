using KungFood.Domain.Menus;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Menus.MenuExamples;

namespace KungFood.Specs.Rules.Menus;

public class MenuTimelines
{
    [Test]
    public async Task A_recipe_with_only_a_total_time_starts_that_long_before_serving()
    {
        var timeline = BuildTimeline(Christmas, Five, CreateTimedDish("Roast turkey", total: 270));

        await Assert
            .That(SplitLines(timeline))
            .IsEquivalentTo(
                ["2026-12-25 12:30 Start Roast turkey", "2026-12-25 17:00 Serve"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_recipe_with_prep_and_cook_but_no_total_starts_at_their_sum_and_starts_cooking_at_its_cook_time()
    {
        var timeline = BuildTimeline(Christmas, Five, CreateTimedDish("Gravy", prep: 15, cook: 30));

        await Assert
            .That(SplitLines(timeline))
            .IsEquivalentTo(
                [
                    "2026-12-25 16:15 Start Gravy",
                    "2026-12-25 16:30 StartCooking Gravy",
                    "2026-12-25 17:00 Serve",
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_total_beats_the_sum_of_prep_and_cook()
    {
        var timeline = BuildTimeline(
            Christmas,
            Five,
            CreateTimedDish("Stew", total: 120, prep: 15, cook: 30)
        );

        await Assert.That(SplitLines(timeline).First()).IsEqualTo("2026-12-25 15:00 Start Stew");
    }

    [Test]
    public async Task A_total_and_a_shorter_cook_time_give_both_a_start_and_a_start_cooking()
    {
        var timeline = BuildTimeline(
            Christmas,
            Five,
            CreateTimedDish("Roast turkey", total: 270, cook: 240)
        );

        await Assert
            .That(SplitLines(timeline))
            .IsEquivalentTo(
                [
                    "2026-12-25 12:30 Start Roast turkey",
                    "2026-12-25 13:00 StartCooking Roast turkey",
                    "2026-12-25 17:00 Serve",
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    [Arguments(270)]
    [Arguments(300)]
    public async Task A_cook_time_that_is_not_below_the_total_is_one_start_cooking_at_the_total(
        int cook
    )
    {
        var timeline = BuildTimeline(
            Christmas,
            Five,
            CreateTimedDish("Roast turkey", total: 270, cook: cook)
        );

        await Assert
            .That(SplitLines(timeline))
            .IsEquivalentTo(
                ["2026-12-25 12:30 StartCooking Roast turkey", "2026-12-25 17:00 Serve"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_recipe_with_only_a_cook_time_gives_only_a_start_cooking()
    {
        var timeline = BuildTimeline(Christmas, Five, CreateTimedDish("Rice", cook: 20));

        await Assert
            .That(SplitLines(timeline))
            .IsEquivalentTo(
                ["2026-12-25 16:40 StartCooking Rice", "2026-12-25 17:00 Serve"],
                CollectionOrdering.Matching
            );
        await Assert.That(timeline.UntimedDishIds).IsEmpty();
    }

    [Test]
    public async Task A_recipe_with_no_times_is_untimed_and_not_in_the_timeline()
    {
        var rolls = CreateTimedDish("Rolls");
        var prepOnly = CreateTimedDish("Salad", prep: 10);

        var timeline = BuildTimeline(Christmas, Five, rolls, prepOnly);

        await Assert.That(SplitLines(timeline)).IsEquivalentTo(["2026-12-25 17:00 Serve"]);
        await Assert
            .That(timeline.UntimedDishIds)
            .IsEquivalentTo([rolls.DishId, prepOnly.DishId], CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_entry_can_fall_on_the_day_before_and_serve_stays_on_the_serving_day()
    {
        var timeline = BuildTimeline(
            Christmas,
            new TimeOnly(10, 0),
            CreateTimedDish("Ham", total: 900)
        );

        await Assert
            .That(SplitLines(timeline))
            .IsEquivalentTo(
                ["2026-12-24 19:00 Start Ham", "2026-12-25 10:00 Serve"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Entries_at_the_same_time_come_in_dish_order_and_a_start_before_a_start_cooking()
    {
        var timeline = BuildTimeline(
            Christmas,
            Five,
            CreateTimedDish("Soup", total: 120),
            CreateTimedDish("Bread", total: 120, cook: 60),
            CreateTimedDish("Pie", total: 120)
        );

        await Assert
            .That(SplitLines(timeline))
            .IsEquivalentTo(
                [
                    "2026-12-25 15:00 Start Soup",
                    "2026-12-25 15:00 Start Bread",
                    "2026-12-25 15:00 Start Pie",
                    "2026-12-25 16:00 StartCooking Bread",
                    "2026-12-25 17:00 Serve",
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Entries_of_an_earlier_dish_come_before_the_start_cooking_of_a_dish_with_the_same_time()
    {
        var timeline = BuildTimeline(
            Christmas,
            Five,
            CreateTimedDish("Rice", cook: 30),
            CreateTimedDish("Soup", total: 30)
        );

        await Assert
            .That(SplitLines(timeline).Take(2))
            .IsEquivalentTo(
                ["2026-12-25 16:30 StartCooking Rice", "2026-12-25 16:30 Start Soup"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_menu_with_no_dishes_has_only_serve()
    {
        var timeline = BuildTimeline(Christmas, Five);

        await Assert.That(SplitLines(timeline)).IsEquivalentTo(["2026-12-25 17:00 Serve"]);
    }
}
