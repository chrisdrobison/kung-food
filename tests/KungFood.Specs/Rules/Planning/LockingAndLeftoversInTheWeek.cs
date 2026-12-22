using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class LockingAndLeftoversInTheWeek
{
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", null, []);

    private sealed record Dish(CandidateRecipe Recipe, params LineFood[] Lines);

    private static LineFood CreateLineFood(string name, FoodCategory category) =>
        new(Guid.NewGuid(), new Food(name, name, [], category, FoodAisle.Produce));

    private static Dish CreatePlainDish(string title) =>
        new(new CandidateRecipe(Guid.NewGuid(), title));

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

    private static IEnumerable<Dish> CreateDishLibrary(int count) =>
        Enumerable.Range(0, count).Select(i => CreatePlainDish($"Recipe {i:00}"));

    private static WeekProposal Propose(
        IEnumerable<Dish> dishes,
        IReadOnlyList<DateOnly> days,
        IReadOnlyList<(Dish Dish, DateOnly Day)>? locked = null,
        int leftovers = 0,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        IReadOnlySet<Guid>? without = null
    )
    {
        var all = dishes.ToList();
        var known = all.Concat((locked ?? []).Select(l => l.Dish)).DistinctBy(d => d.Recipe.Id);
        return WeekProposer.Propose(
            new WeekProposalFacts(
                [.. known.Select(d => d.Recipe)],
                verdicts ?? [],
                new Dictionary<Guid, DateOnly>(),
                [],
                new HashSet<Guid>(),
                [.. days.Select(d => new ProposalNight(d, [Sam], null))],
                GetDayOfWeek(0),
                without ?? new HashSet<Guid>(),
                known.ToDictionary(d => d.Recipe.Id, d => (IReadOnlyList<LineFood>)d.Lines),
                Week,
                [.. (locked ?? []).Select(l => new LockedPick(l.Day, l.Dish.Recipe.Id))],
                leftovers
            )
        );
    }

    private static ProposalVerdict CreateVerdict(Dish dish, Verdict verdict) =>
        new(dish.Recipe.Id, Sam.Id, Sam.Name, verdict);

    [Test]
    public async Task A_kept_pick_stays_on_its_day_with_no_alternates_even_when_it_would_not_be_chosen()
    {
        var kept = CreatePlainDish("Kept");
        var dishes = CreateDishLibrary(8).ToList();

        var proposal = Propose(
            dishes,
            [GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3)],
            locked: [(kept, GetDayOfWeek(2))],
            verdicts: [CreateVerdict(kept, Verdict.Refused)]
        );

        var day = proposal.Days[1];
        await Assert.That(day.Pick!.RecipeId).IsEqualTo(kept.Recipe.Id);
        await Assert.That(day.Locked).IsTrue();
        await Assert.That(day.Alternates).IsEmpty();
        await Assert.That(proposal.Days[0].Locked).IsFalse();
    }

    [Test]
    public async Task A_kept_pick_is_never_picked_for_another_night_or_left_out_by_without()
    {
        var kept = CreatePlainDish("Kept");
        var dishes = CreateDishLibrary(8).ToList();

        var proposal = Propose(
            dishes,
            [GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3)],
            locked: [(kept, GetDayOfWeek(3))],
            verdicts: [CreateVerdict(kept, Verdict.Loved)],
            without: new HashSet<Guid> { kept.Recipe.Id }
        );

        var picks = proposal.Days.Select(d => d.Pick!.RecipeId).ToList();
        await Assert.That(picks.Count(id => id == kept.Recipe.Id)).IsEqualTo(1);
        await Assert.That(proposal.Days[2].Pick!.RecipeId).IsEqualTo(kept.Recipe.Id);
        await Assert
            .That(proposal.Days.SelectMany(d => d.Alternates).Select(a => a.RecipeId))
            .DoesNotContain(kept.Recipe.Id);
    }

    [Test]
    public async Task A_kept_pick_counts_for_the_variety_of_the_nights_beside_it()
    {
        var kept = CreatePoultryDish("Kept roast");
        var curry = CreatePoultryDish("Curry");
        var bake = CreateFishDish("Bake");

        var proposal = Propose(
            [curry, bake],
            [GetDayOfWeek(1), GetDayOfWeek(2)],
            locked: [(kept, GetDayOfWeek(1))],
            verdicts: [CreateVerdict(curry, Verdict.Loved), CreateVerdict(bake, Verdict.Liked)]
        );

        await Assert.That(proposal.Days[1].Pick!.Title).IsEqualTo("Bake");
    }

    [Test]
    public async Task The_nights_that_are_not_kept_are_asked_for_again_and_follow_the_tie_break()
    {
        var kept = CreatePlainDish("Kept");
        var dishes = CreateDishLibrary(20).ToList();
        var days = new[] { GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3) };

        var first = Propose(dishes, days, locked: [(kept, GetDayOfWeek(2))]);
        var again = Propose(dishes, days, locked: [(kept, GetDayOfWeek(2))]);
        var other = Propose(
            dishes,
            days,
            locked: [(kept, GetDayOfWeek(2))],
            without: first.Days.Where(d => !d.Locked).Select(d => d.Pick!.RecipeId).ToHashSet()
        );

        await Assert.That(again).IsEquivalentTo(first);
        await Assert.That(other.Days[1].Pick!.RecipeId).IsEqualTo(kept.Recipe.Id);
        await Assert.That(other.Days[0].Pick!.RecipeId).IsNotEqualTo(first.Days[0].Pick!.RecipeId);
        await Assert.That(other.Days[2].Pick!.RecipeId).IsNotEqualTo(first.Days[2].Pick!.RecipeId);
    }

    [Test]
    public async Task A_leftovers_night_is_of_an_earlier_pick_one_to_three_days_before_which_is_cooked_for_two()
    {
        var proposal = Propose(
            CreateDishLibrary(12),
            [GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3), GetDayOfWeek(4)],
            leftovers: 1
        );

        var night = proposal.Days.Single(d => d.Leftovers is not null);
        var source = proposal.Days.Single(d => d.Day == night.Leftovers!.SourceDay);
        await Assert.That(night.Pick).IsNull();
        await Assert.That(night.Alternates).IsEmpty();
        await Assert.That(night.Day.DayNumber - source.Day.DayNumber).IsBetween(1, 3);
        await Assert.That(night.Leftovers!.RecipeId).IsEqualTo(source.Pick!.RecipeId);
        await Assert.That(night.Leftovers.Title).IsEqualTo(source.Pick.Title);
        await Assert.That(source.Scale).IsEqualTo(2);
        await Assert
            .That(
                proposal
                    .Days.Where(d => d.Pick is not null)
                    .All(d => d.Scale == (d == source ? 2 : 1))
            )
            .IsTrue();
        await Assert.That(night.Eaters.Select(e => e.Id)).IsEquivalentTo([Sam.Id]);
    }

    [Test]
    public async Task The_number_of_leftovers_nights_is_met_with_each_pick_the_source_of_at_most_one()
    {
        var proposal = Propose(
            CreateDishLibrary(12),
            [GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3), GetDayOfWeek(4), GetDayOfWeek(5)],
            leftovers: 2
        );

        var nights = proposal.Days.Where(d => d.Leftovers is not null).ToList();
        await Assert.That(nights.Count).IsEqualTo(2);
        await Assert
            .That(nights.Select(n => n.Leftovers!.SourceDay).Distinct().Count())
            .IsEqualTo(2);
        await Assert.That(proposal.Days.Count(d => d.Pick is not null)).IsEqualTo(3);
        await Assert.That(proposal.Days.Count(d => d.Scale == 2)).IsEqualTo(2);
    }

    [Test]
    public async Task Leftovers_are_kept_to_as_many_nights_as_have_a_source_in_reach()
    {
        var farApart = Propose(
            CreateDishLibrary(6),
            [GetDayOfWeek(1), GetDayOfWeek(5)],
            leftovers: 1
        );
        var oneDay = Propose(
            CreateDishLibrary(6),
            [GetDayOfWeek(1), GetDayOfWeek(2)],
            leftovers: 2
        );

        await Assert
            .That(farApart.Days.All(d => d.Leftovers is null && d.Pick is not null))
            .IsTrue();
        await Assert.That(oneDay.Days[0].Leftovers).IsNull();
        await Assert.That(oneDay.Days[1].Leftovers!.SourceDay).IsEqualTo(GetDayOfWeek(1));
    }

    [Test]
    public async Task A_kept_night_is_never_leftovers_but_can_be_the_source_of_one()
    {
        var kept = CreatePlainDish("Kept");

        var proposal = Propose(
            CreateDishLibrary(8),
            [GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3)],
            locked: [(kept, GetDayOfWeek(2))],
            leftovers: 2
        );

        await Assert.That(proposal.Days[0].Leftovers).IsNull();
        await Assert.That(proposal.Days[1].Pick!.RecipeId).IsEqualTo(kept.Recipe.Id);
        await Assert.That(proposal.Days[1].Leftovers).IsNull();
        await Assert.That(proposal.Days[2].Leftovers).IsNotNull();
    }

    [Test]
    public async Task A_leftovers_night_adds_nothing_to_the_variety_of_the_week_and_the_answer_is_the_same_each_time()
    {
        var days = new[] { GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3), GetDayOfWeek(4) };
        var dishes = CreateDishLibrary(15).ToList();

        var first = Propose(dishes, days, leftovers: 1);
        var again = Propose(dishes, days, leftovers: 1);

        await Assert.That(again).IsEquivalentTo(first);
        await Assert
            .That(
                first
                    .Days.Where(d => d.Pick is not null)
                    .Select(d => d.Pick!.RecipeId)
                    .Distinct()
                    .Count()
            )
            .IsEqualTo(3);
    }

    [Test]
    public async Task Asking_for_no_locks_or_leftovers_locks_scales_and_reuses_no_night()
    {
        var dishes = CreateDishLibrary(12).ToList();
        var days = new[] { GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3) };

        var plain = Propose(dishes, days);
        var asked = Propose(dishes, days, locked: [], leftovers: 0);

        await Assert.That(asked).IsEquivalentTo(plain);
        await Assert
            .That(plain.Days.All(d => !d.Locked && d.Scale == 1 && d.Leftovers is null))
            .IsTrue();
    }
}
