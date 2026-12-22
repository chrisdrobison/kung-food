using KungFood.Domain.Cookbooks;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Cookbooks;

public class CookbookOrders
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();
    private static readonly Guid Soups = Guid.NewGuid();
    private static readonly Guid Bakes = Guid.NewGuid();
    private static readonly Guid Outside = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static Cookbook CreateCookbook(
        IReadOnlyList<Guid> unsectioned,
        params CookbookSection[] sections
    ) => new(Guid.NewGuid(), "Weeknights", null, At, At, unsectioned, sections);

    private static CookbookSectionOrder CreateSection(Guid id, params Guid[] recipes) =>
        new(id, recipes);

    [Test]
    public async Task The_same_recipes_each_once_in_any_order_are_an_order_of_a_cookbook_without_sections()
    {
        var book = CreateCookbook([A, B]);

        await Assert.That(CookbookRules.IsOrderOf([B, A], [], book)).IsTrue();
        await Assert.That(CookbookRules.IsOrderOf([A, B], [], book)).IsTrue();
        await Assert.That(CookbookRules.IsOrderOf([], [], CreateCookbook([]))).IsTrue();
    }

    [Test]
    public async Task A_recipe_may_move_between_sections_and_sections_may_change_places()
    {
        var book = CreateCookbook(
            [A],
            new CookbookSection(Soups, "Soups", [B]),
            new(Bakes, "Bakes", [C])
        );

        await Assert
            .That(
                CookbookRules.IsOrderOf(
                    [A],
                    [CreateSection(Soups, B), CreateSection(Bakes, C)],
                    book
                )
            )
            .IsTrue();
        await Assert
            .That(
                CookbookRules.IsOrderOf(
                    [A],
                    [CreateSection(Bakes, C), CreateSection(Soups, B)],
                    book
                )
            )
            .IsTrue();
        await Assert
            .That(
                CookbookRules.IsOrderOf(
                    [],
                    [CreateSection(Soups, B, A), CreateSection(Bakes, C)],
                    book
                )
            )
            .IsTrue();
        await Assert
            .That(
                CookbookRules.IsOrderOf(
                    [A, B, C],
                    [CreateSection(Soups), CreateSection(Bakes)],
                    book
                )
            )
            .IsTrue();
    }

    [Test]
    [Arguments("recipe missing")]
    [Arguments("recipe extra")]
    [Arguments("recipe unknown")]
    [Arguments("recipe repeated")]
    [Arguments("recipe in two places")]
    [Arguments("section missing")]
    [Arguments("section extra")]
    [Arguments("section unknown")]
    [Arguments("section repeated")]
    [Arguments("sections left out")]
    public async Task An_order_that_is_not_exactly_the_cookbook_s_recipes_and_sections_is_refused(
        string kind
    )
    {
        var book = CreateCookbook([A, B], new CookbookSection(Soups, "Soups", [C]));
        var soups = CreateSection(Soups, C);
        (Guid[] Unsectioned, CookbookSectionOrder[] Sections) proposed = kind switch
        {
            "recipe missing" => ([B], [soups]),
            "recipe extra" => ([A, B, Outside], [soups]),
            "recipe unknown" => ([A, Outside], [soups]),
            "recipe repeated" => ([A, B, B], [soups]),
            "recipe in two places" => ([A, B, C], [soups]),
            "section missing" => ([A, B], []),
            "section extra" => ([A, B], [soups, CreateSection(Bakes)]),
            "section unknown" => ([A, B], [CreateSection(Bakes, C)]),
            "section repeated" => ([A, B], [soups, soups]),
            _ => ([A, B, C], []),
        };

        await Assert
            .That(CookbookRules.IsOrderOf(proposed.Unsectioned, proposed.Sections, book))
            .IsFalse();
    }

    [Test]
    public async Task The_cookbook_s_one_order_is_the_recipes_in_no_section_then_each_section_s()
    {
        var book = CreateCookbook(
            [A],
            new CookbookSection(Soups, "Soups", [B]),
            new CookbookSection(Bakes, "Bakes", []),
            new CookbookSection(Guid.NewGuid(), "Sides", [C])
        );

        await Assert.That(book.RecipeIds).IsEquivalentTo([A, B, C], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_cookbook_made_without_sections_has_all_its_recipes_in_no_section()
    {
        var book = new Cookbook(Guid.NewGuid(), "Weeknights", null, At, At, [A, B]);

        await Assert.That(book.Sections).IsEmpty();
        await Assert
            .That(book.UnsectionedRecipeIds)
            .IsEquivalentTo([A, B], CollectionOrdering.Matching);
        await Assert.That(book.RecipeIds).IsEquivalentTo([A, B], CollectionOrdering.Matching);
    }
}
