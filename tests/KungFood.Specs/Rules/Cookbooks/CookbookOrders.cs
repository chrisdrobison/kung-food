using KungFood.Domain.Cookbooks;

namespace KungFood.Specs.Rules.Cookbooks;

public class CookbookOrders
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid Outside = Guid.NewGuid();

    [Test]
    public async Task The_same_recipes_each_once_in_any_order_are_a_reordering()
    {
        await Assert.That(CookbookRules.IsReorderingOf([B, A], [A, B])).IsTrue();
        await Assert.That(CookbookRules.IsReorderingOf([A, B], [A, B])).IsTrue();
        await Assert.That(CookbookRules.IsReorderingOf([], [])).IsTrue();
    }

    [Test]
    [Arguments("missing")]
    [Arguments("extra")]
    [Arguments("unknown")]
    [Arguments("repeated")]
    public async Task An_order_that_is_not_exactly_the_cookbook_s_recipes_is_not_a_reordering(
        string kind
    )
    {
        IReadOnlyList<Guid> proposed = kind switch
        {
            "missing" => [B],
            "extra" => [B, A, Outside],
            "unknown" => [B, Outside],
            _ => [B, B],
        };

        await Assert.That(CookbookRules.IsReorderingOf(proposed, [A, B])).IsFalse();
    }
}
