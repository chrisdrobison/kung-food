using KungFood.Domain.Cookbooks;

namespace KungFood.Specs.Rules.Cookbooks;

public class MarkingRecipesAsDifferent
{
    private static readonly DateTimeOffset At = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Two_to_fifty_recipes_of_the_cookbook_each_once_can_be_marked()
    {
        Guid[] held = [.. Enumerable.Range(0, 51).Select(_ => Guid.NewGuid())];
        var book = new Cookbook(Guid.NewGuid(), "Weeknights", null, At, At, held);

        await Assert.That(CookbookRules.IsDifferentMarkFor(held[..2], book)).IsTrue();
        await Assert.That(CookbookRules.IsDifferentMarkFor(held[..50], book)).IsTrue();
        await Assert.That(CookbookRules.IsDifferentMarkFor(held, book)).IsFalse();
        await Assert.That(CookbookRules.IsDifferentMarkFor(held[..1], book)).IsFalse();
        await Assert.That(CookbookRules.IsDifferentMarkFor([], book)).IsFalse();
        await Assert.That(CookbookRules.IsDifferentMarkFor([held[0], held[0]], book)).IsFalse();
        await Assert
            .That(CookbookRules.IsDifferentMarkFor([held[0], Guid.NewGuid()], book))
            .IsFalse();
    }

    [Test]
    public async Task A_pair_of_recipes_has_no_order()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());

        await Assert.That(new RecipePair(a, b)).IsEqualTo(new RecipePair(b, a));
        await Assert.That(new RecipePair(a, b)).IsNotEqualTo(new RecipePair(a, Guid.NewGuid()));
    }
}
