using System.Numerics;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using TUnit.Assertions.Enums;

namespace KungFood.Testing;

/// <summary>What every <see cref="IWeekPlanRepository"/> does. The Postgres adapter inherits it.</summary>
public abstract class WeekPlanRepositoryContract
{
    private static readonly DateOnly ThisMonday = new(2026, 12, 14);
    private static readonly DateOnly NextMonday = new(2026, 12, 21);
    private static readonly DateTimeOffset Moment = new(2026, 12, 15, 9, 30, 15, TimeSpan.Zero);

    protected abstract Task<IWeekPlanRepository> CreateRepositoryAsync();

    /// <summary>A household the repository can keep plans for.</summary>
    protected abstract Task<Guid> CreateHouseholdAsync();

    [Test]
    public async Task A_week_nobody_planned_reads_as_an_empty_plan_of_that_week()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();

        var plan = await repository.GetAsync(household, ThisMonday);

        await Assert.That(plan.Monday).IsEqualTo(ThisMonday);
        await Assert.That(plan.Meals).IsEmpty();
        await Assert.That(plan.AddedToShoppingAt).IsNull();
        await Assert.That(await repository.ListAsync(household, ThisMonday, NextMonday)).IsEmpty();
    }

    [Test]
    public async Task A_change_is_given_the_empty_plan_of_its_week_and_afterwards_the_plan_as_kept()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        WeekPlan? first = null;
        WeekPlan? second = null;
        var meal = CreateEatingOutMeal(NextMonday.AddDays(2), 0);

        await repository.UpdateAsync(household, NextMonday, plan =>
        {
            first = plan;
            return plan with { Meals = [meal] };
        });
        await repository.UpdateAsync(household, NextMonday, plan =>
        {
            second = plan;
            return plan;
        });

        await Assert.That(first!.Monday).IsEqualTo(NextMonday);
        await Assert.That(first.Meals).IsEmpty();
        await Assert.That(first.AddedToShoppingAt).IsNull();
        await Assert.That(second!.Meals.Select(m => m.Id)).IsEquivalentTo([meal.Id]);
    }

    [Test]
    public async Task A_change_that_returns_nothing_keeps_nothing_and_the_plan_returned_is_the_plan_kept()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var meal = CreateEatingOutMeal(ThisMonday.AddDays(1), 0);

        var nothingOnNothing = await repository.UpdateAsync(household, ThisMonday, _ => null);
        var kept = await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [meal],
            }
        );
        var nothingOnSomething = await repository.UpdateAsync(household, ThisMonday, _ => null);

        await Assert.That(nothingOnNothing).IsNull();
        await Assert.That(nothingOnSomething).IsNull();
        await Assert.That(kept!.Meals.Select(m => m.Id)).IsEquivalentTo([meal.Id]);
        await AssertSameAsync(kept, await repository.GetAsync(household, ThisMonday));
        await Assert
            .That(await repository.ListAsync(household, ThisMonday, ThisMonday))
            .HasSingleItem();
    }

    [Test]
    public async Task A_change_that_throws_keeps_nothing_and_lets_the_failure_through()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var kept = await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [CreateEatingOutMeal(ThisMonday, 0)],
            }
        );

        await Assert
            .That(async () =>
                await repository.UpdateAsync(household, ThisMonday, _ =>
                    throw new InvalidOperationException("Not today.")
                )
            )
            .Throws<InvalidOperationException>();

        await AssertSameAsync(kept!, await repository.GetAsync(household, ThisMonday));
    }

    [Test]
    public async Task Each_kind_of_meal_comes_back_with_its_recipe_title_scale_eaters_note_and_state()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (robin, ada, sam) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var tuesday = ThisMonday.AddDays(1);
        var bread = CreateMeal(
            tuesday,
            0,
            PlannedMealKind.Recipe,
            Guid.NewGuid(),
            "Bread",
            new Rational(3, 2),
            [sam, robin, ada],
            "for guests"
        ) with
        {
            ShoppedScale = new Rational(3, 2),
        };
        var leftovers = CreateMeal(
            tuesday,
            1,
            PlannedMealKind.Leftovers,
            null,
            null,
            Rational.One,
            [robin],
            null
        ) with
        {
            LeftoversOf = bread.Id,
        };
        var eatingOut = CreateEatingOutMeal(tuesday, 2);
        var skipped = CreateMeal(
            ThisMonday.AddDays(3),
            0,
            PlannedMealKind.Recipe,
            Guid.NewGuid(),
            "Stew",
            new Rational(1, 3),
            [],
            ""
        ) with
        {
            SkippedAt = Moment,
            ShoppedScale = new Rational(2, 3),
        };
        var huge = CreateMeal(
            ThisMonday.AddDays(6),
            0,
            PlannedMealKind.Recipe,
            Guid.NewGuid(),
            "Feast",
            new Rational(BigInteger.Pow(10, 30) + 1, 7),
            [robin],
            null
        ) with
        {
            ShoppedScale = new Rational(BigInteger.Pow(10, 30) + 3, 11),
        };
        var plan = new WeekPlan(
            ThisMonday,
            [bread, leftovers, eatingOut, skipped, huge],
            Moment.AddHours(1)
        );

        var kept = await repository.UpdateAsync(household, ThisMonday, _ => plan);

        await AssertSameAsync(plan, kept!);
        await AssertSameAsync(plan, await repository.GetAsync(household, ThisMonday));
    }

    [Test]
    public async Task Notes_and_titles_come_back_as_given_including_non_ascii_empty_and_the_longest()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var monday = ThisMonday;
        var longest = CreateMeal(
            monday,
            0,
            PlannedMealKind.Recipe,
            Guid.NewGuid(),
            new string('ü', RecipeRules.TitleMaxLength),
            Rational.One,
            [],
            new string('日', WeekPlanRules.NoteMaxLength)
        );
        var awkward = CreateMeal(
            monday,
            1,
            PlannedMealKind.Recipe,
            Guid.NewGuid(),
            "Crème brûlée, \"quoted\", 100% of _ and \\",
            Rational.One,
            [],
            "  spaced  "
        );
        var blank = CreateMeal(
            monday,
            2,
            PlannedMealKind.EatingOut,
            null,
            null,
            Rational.One,
            [],
            ""
        );
        var none = CreateMeal(
            monday,
            3,
            PlannedMealKind.EatingOut,
            null,
            null,
            Rational.One,
            [],
            null
        );
        var plan = new WeekPlan(monday, [longest, awkward, blank, none]);

        await repository.UpdateAsync(household, monday, _ => plan);

        await AssertSameAsync(plan, await repository.GetAsync(household, monday));
    }

    [Test]
    public async Task Meals_are_read_by_day_then_position_whatever_order_they_were_given_in()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (thursday, monday, wednesday) = (
            ThisMonday.AddDays(3),
            ThisMonday,
            ThisMonday.AddDays(2)
        );
        var late = CreateEatingOutMeal(thursday, 0);
        var second = CreateEatingOutMeal(monday, 1);
        var first = CreateEatingOutMeal(monday, 0);
        var middle = CreateEatingOutMeal(wednesday, 0);
        var third = CreateEatingOutMeal(monday, 2);

        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [late, second, middle, third, first],
            }
        );

        await Assert
            .That((await repository.GetAsync(household, ThisMonday)).Meals.Select(m => m.Id))
            .IsEquivalentTo(
                [first.Id, second.Id, third.Id, middle.Id, late.Id],
                CollectionOrdering.Matching
            );
        await Assert
            .That(
                (await repository.ListAsync(household, ThisMonday, ThisMonday))
                    .Single()
                    .Meals.Select(m => m.Id)
            )
            .IsEquivalentTo(
                [first.Id, second.Id, third.Id, middle.Id, late.Id],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_change_replaces_the_whole_week_and_can_set_and_clear_when_it_was_added_to_shopping()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (kept, dropped, edited) = (
            CreateEatingOutMeal(ThisMonday, 0),
            CreateEatingOutMeal(ThisMonday, 1),
            CreateEatingOutMeal(ThisMonday.AddDays(1), 0)
        );
        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [kept, dropped, edited],
                AddedToShoppingAt = Moment,
            }
        );

        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals =
                [
                    kept with
                    {
                        Note = "Changed",
                    },
                    edited with
                    {
                        Position = 0,
                        Day = ThisMonday.AddDays(2),
                    },
                ],
            }
        );
        var afterEdit = await repository.GetAsync(household, ThisMonday);
        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                AddedToShoppingAt = null,
            }
        );

        await Assert.That(afterEdit.AddedToShoppingAt).IsEqualTo(Moment);
        await Assert
            .That(afterEdit.Meals.Select(m => m.Id))
            .IsEquivalentTo([kept.Id, edited.Id], CollectionOrdering.Matching);
        await Assert.That(afterEdit.Meals[0].Note).IsEqualTo("Changed");
        await Assert.That(afterEdit.Meals[1].Day).IsEqualTo(ThisMonday.AddDays(2));
        await Assert
            .That((await repository.GetAsync(household, ThisMonday)).AddedToShoppingAt)
            .IsNull();
    }

    [Test]
    public async Task A_week_emptied_of_meals_keeps_when_it_was_added_to_shopping_and_is_not_listed()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [CreateEatingOutMeal(ThisMonday, 0)],
            }
        );

        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [],
                AddedToShoppingAt = Moment,
            }
        );

        var plan = await repository.GetAsync(household, ThisMonday);
        await Assert.That(plan.Meals).IsEmpty();
        await Assert.That(plan.AddedToShoppingAt).IsEqualTo(Moment);
        await Assert.That(await repository.ListAsync(household, ThisMonday, NextMonday)).IsEmpty();
    }

    [Test]
    public async Task The_earliest_and_latest_weeks_the_calendar_allows_are_kept()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (first, last) = (WeekPlanRules.EarliestMonday, WeekPlanRules.LatestMonday);
        var early = CreateEatingOutMeal(first, 0);
        var late = CreateEatingOutMeal(last.AddDays(6), 0);

        await repository.UpdateAsync(household, first, plan => plan with { Meals = [early] });
        await repository.UpdateAsync(household, last, plan => plan with { Meals = [late] });

        await Assert
            .That((await repository.GetAsync(household, first)).Meals.Single().Day)
            .IsEqualTo(first);
        await Assert
            .That((await repository.GetAsync(household, last)).Meals.Single().Day)
            .IsEqualTo(last.AddDays(6));
    }

    [Test]
    public async Task Weeks_are_kept_apart_and_so_are_households()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var other = await CreateHouseholdAsync();
        var (mine, theirs) = (
            CreateEatingOutMeal(ThisMonday, 0),
            CreateEatingOutMeal(ThisMonday, 0) with
            {
                Note = "theirs",
            }
        );
        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [mine],
                AddedToShoppingAt = Moment,
            }
        );

        var nextWeek = await repository.GetAsync(household, NextMonday);
        var theirWeek = await repository.GetAsync(other, ThisMonday);
        await repository.UpdateAsync(other, ThisMonday, plan => plan with { Meals = [theirs] });

        await Assert.That(nextWeek.Meals).IsEmpty();
        await Assert.That(theirWeek.Meals).IsEmpty();
        await Assert.That(theirWeek.AddedToShoppingAt).IsNull();
        var read = await repository.GetAsync(household, ThisMonday);
        await Assert.That(read.Meals.Single().Id).IsEqualTo(mine.Id);
        await Assert.That(read.Meals.Single().Note).IsNull();
        await Assert.That(read.AddedToShoppingAt).IsEqualTo(Moment);
        await Assert
            .That((await repository.GetAsync(other, ThisMonday)).Meals.Single().Note)
            .IsEqualTo("theirs");
        await Assert
            .That((await repository.GetAsync(other, ThisMonday)).AddedToShoppingAt)
            .IsNull();
    }

    [Test]
    public async Task The_next_planned_day_of_a_recipe_is_the_first_on_or_after_the_day_asked_across_weeks()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var recipe = Guid.NewGuid();
        var (tuesday, nextThursday) = (ThisMonday.AddDays(1), NextMonday.AddDays(3));
        await repository.UpdateAsync(household, NextMonday, plan =>
            plan with
            {
                Meals =
                [
                    CreateRecipeMeal(nextThursday, 0, recipe),
                    CreateRecipeMeal(NextMonday.AddDays(5), 0, Guid.NewGuid()),
                ],
            }
        );
        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals =
                [
                    CreateEatingOutMeal(tuesday, 0),
                    CreateRecipeMeal(tuesday, 1, recipe),
                    CreateRecipeMeal(ThisMonday.AddDays(4), 0, recipe),
                ],
            }
        );

        await Assert
            .That(
                await repository.FindNextPlannedDateAsync(
                    household,
                    recipe,
                    ThisMonday.AddDays(-30)
                )
            )
            .IsEqualTo(tuesday);
        await Assert
            .That(await repository.FindNextPlannedDateAsync(household, recipe, tuesday))
            .IsEqualTo(tuesday);
        await Assert
            .That(await repository.FindNextPlannedDateAsync(household, recipe, tuesday.AddDays(1)))
            .IsEqualTo(ThisMonday.AddDays(4));
        await Assert
            .That(
                await repository.FindNextPlannedDateAsync(household, recipe, ThisMonday.AddDays(5))
            )
            .IsEqualTo(nextThursday);
        await Assert
            .That(
                await repository.FindNextPlannedDateAsync(
                    household,
                    recipe,
                    nextThursday.AddDays(1)
                )
            )
            .IsNull();
        await Assert
            .That(await repository.FindNextPlannedDateAsync(household, Guid.NewGuid(), ThisMonday))
            .IsNull();
    }

    [Test]
    public async Task Another_household_never_finds_the_next_planned_day_or_the_listed_weeks_of_this_one()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var other = await CreateHouseholdAsync();
        var recipe = Guid.NewGuid();
        await repository.UpdateAsync(household, ThisMonday, plan =>
            plan with
            {
                Meals = [CreateRecipeMeal(ThisMonday, 0, recipe)],
            }
        );

        await Assert
            .That(await repository.FindNextPlannedDateAsync(other, recipe, ThisMonday))
            .IsNull();
        await Assert.That(await repository.ListAsync(other, ThisMonday, NextMonday)).IsEmpty();
        await Assert
            .That(await repository.FindNextPlannedDateAsync(household, recipe, ThisMonday))
            .IsEqualTo(ThisMonday);
    }

    [Test]
    public async Task Weeks_with_a_meal_are_listed_earliest_first_between_the_two_mondays_both_included()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var weeks = Enumerable.Range(0, 5).Select(i => ThisMonday.AddDays(7 * i)).ToArray();
        var meals = weeks.Select(w => CreateEatingOutMeal(w.AddDays(1), 0)).ToArray();
        foreach (var i in new[] { 3, 0, 4, 2 })
            await repository.UpdateAsync(household, weeks[i], plan =>
                plan with
                {
                    Meals = [meals[i]],
                }
            );
        await repository.UpdateAsync(household, weeks[1], plan =>
            plan with
            {
                AddedToShoppingAt = Moment,
            }
        );

        var inside = await repository.ListAsync(household, weeks[2], weeks[3]);
        var everything = await repository.ListAsync(household, weeks[0], weeks[4]);

        await Assert
            .That(inside.Select(p => p.Monday))
            .IsEquivalentTo([weeks[2], weeks[3]], CollectionOrdering.Matching);
        await Assert
            .That(everything.Select(p => p.Monday))
            .IsEquivalentTo([weeks[0], weeks[2], weeks[3], weeks[4]], CollectionOrdering.Matching);
        await Assert.That(everything[1].Meals.Single().Id).IsEqualTo(meals[2].Id);
        await Assert
            .That(await repository.ListAsync(household, weeks[4].AddDays(7), weeks[4].AddDays(14)))
            .IsEmpty();
    }

    private static PlannedMeal CreateEatingOutMeal(DateOnly day, int position) =>
        CreateMeal(day, position, PlannedMealKind.EatingOut, null, null, Rational.One, [], null);

    private static PlannedMeal CreateRecipeMeal(DateOnly day, int position, Guid recipe) =>
        CreateMeal(day, position, PlannedMealKind.Recipe, recipe, "Bread", Rational.One, [], null);

    private static PlannedMeal CreateMeal(
        DateOnly day,
        int position,
        PlannedMealKind kind,
        Guid? recipe,
        string? title,
        Rational scale,
        Guid[] eaters,
        string? note
    ) => new(Guid.NewGuid(), day, position, kind, recipe, title, scale, eaters, note);

    private static async Task AssertSameAsync(WeekPlan expected, WeekPlan actual)
    {
        await Assert.That(actual.Monday).IsEqualTo(expected.Monday);
        await Assert.That(actual.AddedToShoppingAt).IsEqualTo(expected.AddedToShoppingAt);
        await Assert
            .That(actual.Meals.Select(m => m.Id))
            .IsEquivalentTo(expected.Meals.Select(m => m.Id), CollectionOrdering.Matching);
        foreach (var want in expected.Meals)
        {
            var got = actual.Meals.Single(m => m.Id == want.Id);
            await Assert.That(got.Day).IsEqualTo(want.Day);
            await Assert.That(got.Position).IsEqualTo(want.Position);
            await Assert.That(got.Kind).IsEqualTo(want.Kind);
            await Assert.That(got.RecipeId).IsEqualTo(want.RecipeId);
            await Assert.That(got.RecipeTitle).IsEqualTo(want.RecipeTitle);
            await Assert.That(got.Scale).IsEqualTo(want.Scale);
            await Assert
                .That(got.EaterIds)
                .IsEquivalentTo(want.EaterIds, CollectionOrdering.Matching);
            await Assert.That(got.Note).IsEqualTo(want.Note);
            await Assert.That(got.LeftoversOf).IsEqualTo(want.LeftoversOf);
            await Assert.That(got.SkippedAt).IsEqualTo(want.SkippedAt);
            await Assert.That(got.ShoppedScale).IsEqualTo(want.ShoppedScale);
        }
    }
}
