using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;

namespace KungFood.Specs.Rules.Pantry;

public class TheSimilarFoods
{
    private static IReadOnlyList<IReadOnlyList<string>> Groups => SimilarFoods.Curated.Groups;

    [Test]
    public async Task The_groups_are_not_empty()
    {
        await Assert.That(Groups).IsNotEmpty();
    }

    [Test]
    public async Task Every_food_in_the_groups_is_in_the_food_list()
    {
        var ids = FoodSeed.Foods.Select(f => f.Id).ToHashSet();

        var unknown = Groups.SelectMany(g => g).Where(id => !ids.Contains(id)).Distinct().ToList();

        await Assert.That(unknown).IsEmpty();
    }

    [Test]
    public async Task Every_group_has_two_or_more_foods_and_none_twice()
    {
        var bad = Groups
            .Where(g => g.Count < 2 || g.Distinct().Count() != g.Count)
            .Select(g => string.Join(", ", g))
            .ToList();

        await Assert.That(bad).IsEmpty();
    }

    [Test]
    public async Task No_two_groups_hold_the_same_foods()
    {
        var repeated = Groups
            .GroupBy(g => string.Join('+', g.Order()))
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        await Assert.That(repeated).IsEmpty();
    }
}
