using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;

namespace KungFood.Specs.Rules.Pantry;

public class TheSubstitutes
{
    private static IReadOnlyList<Substitute> Table => Substitutes.Curated.All;

    [Test]
    public async Task The_table_is_not_empty()
    {
        await Assert.That(Table).IsNotEmpty();
    }

    [Test]
    public async Task Every_food_in_the_table_is_in_the_food_list()
    {
        var ids = FoodSeed.Foods.Select(f => f.Id).ToHashSet();

        var unknown = Table
            .SelectMany(s => s.With.Prepend(s.Replaces))
            .Where(id => !ids.Contains(id))
            .Distinct()
            .ToList();

        await Assert.That(unknown).IsEmpty();
    }

    [Test]
    public async Task No_substitute_uses_the_food_it_replaces_or_a_food_twice()
    {
        var bad = Table
            .Where(s =>
                s.With.Count == 0
                || s.With.Contains(s.Replaces)
                || s.With.Distinct().Count() != s.With.Count
            )
            .Select(s => s.Replaces)
            .ToList();

        await Assert.That(bad).IsEmpty();
    }

    [Test]
    public async Task No_two_substitutes_are_alike()
    {
        var repeated = Table
            .GroupBy(s => $"{s.Replaces}>{string.Join('+', s.With.Order())}")
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        await Assert.That(repeated).IsEmpty();
    }

    [Test]
    public async Task Every_how_is_a_short_sentence_that_ends_in_a_full_stop()
    {
        var bad = Table
            .Where(s => !s.How.EndsWith('.') || s.How.Length > 90)
            .Select(s => $"{s.Replaces}: {s.How}")
            .ToList();

        await Assert.That(bad).IsEmpty();
    }
}
