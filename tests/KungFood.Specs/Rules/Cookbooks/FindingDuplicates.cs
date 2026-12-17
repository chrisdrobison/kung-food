using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Cookbooks;

public class FindingDuplicates
{
    private static readonly string[] Five = ["flour", "sugar", "egg", "butter", "milk"];

    private static RecipeFingerprint Recipe(
        string title,
        string[]? foods = null,
        string? source = null
    ) =>
        new(
            Guid.NewGuid(),
            title,
            source is null ? null : new Uri(source),
            foods ?? ["salt", "water"]
        );

    private static IReadOnlyList<DuplicateGroup> Find(params RecipeFingerprint[] recipes) =>
        CookbookDuplicates.Find([.. recipes.Select(r => r.Id)], recipes);

    private static Guid[] Ids(params RecipeFingerprint[] recipes) => [.. recipes.Select(r => r.Id)];

    [Test]
    public async Task Two_recipes_saved_from_one_page_are_a_group_however_the_address_is_spelled_and_whatever_they_are_called()
    {
        var a = Recipe("Pie", source: "https://www.kitchen.example/pie/?ref=home");
        var b = Recipe("Dinner", source: "http://kitchen.example/pie");

        var groups = Find(a, b);

        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert
            .That(groups[0].RecipeIds)
            .IsEquivalentTo(Ids(a, b), CollectionOrdering.Matching);
        await Assert.That(groups[0].Reasons).IsEquivalentTo([LookalikeReason.SameSource]);
    }

    [Test]
    public async Task Recipes_with_no_source_or_with_different_pages_are_not_the_same_source()
    {
        var groups = Find(
            Recipe("Pie", source: "https://kitchen.example/pie"),
            Recipe("Stew", source: "https://kitchen.example/stew"),
            Recipe("Soup"),
            Recipe("Salad")
        );

        await Assert.That(groups).IsEmpty();
    }

    [Test]
    public async Task Titles_with_the_same_words_match_whatever_the_foods()
    {
        var a = Recipe("Banana bread", Five);
        var b = Recipe("Easy Banana Bread", ["banana", "walnut", "rum"]);

        var groups = Find(a, b);

        await Assert
            .That(groups.Select(g => g.Reasons.Single()))
            .IsEquivalentTo([LookalikeReason.MatchingNames]);
    }

    [Test]
    public async Task Blank_titles_and_titles_of_only_dropped_words_never_match()
    {
        var groups = Find(Recipe(""), Recipe("  "), Recipe("The Best Easy Recipe"), Recipe("A"));

        await Assert.That(groups).IsEmpty();
    }

    [Test]
    public async Task Titles_that_share_enough_words_and_foods_are_similar()
    {
        var a = Recipe("Banana bread", Five);
        var b = Recipe("Grandmas banana bread", Five);

        var groups = Find(a, b);

        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert.That(groups[0].Reasons).IsEquivalentTo([LookalikeReason.SimilarContent]);
    }

    [Test]
    public async Task Title_words_at_one_half_are_similar_and_below_it_are_not()
    {
        var atHalf = Find(Recipe("Lemon cake", Five), Recipe("Lemon cake with glaze", Five));
        var below = Find(Recipe("Lemon cake", Five), Recipe("Lemon cake with poppy seed", Five));

        await Assert.That(atHalf).Count().IsEqualTo(1);
        await Assert.That(atHalf[0].Reasons).IsEquivalentTo([LookalikeReason.SimilarContent]);
        await Assert.That(below).IsEmpty();
    }

    [Test]
    public async Task Foods_at_seven_tenths_are_similar_and_below_it_are_not()
    {
        string[] seven = ["f1", "f2", "f3", "f4", "f5", "f6", "f7"];
        string[] six = seven[..6];
        var atSevenTenths = Find(
            Recipe("Banana bread", [.. seven, "x1"]),
            Recipe("Grandmas banana bread", [.. seven, "y1", "y2"])
        );
        var below = Find(
            Recipe("Banana bread", [.. six, "x1", "x2"]),
            Recipe("Grandmas banana bread", [.. six, "y1", "y2"])
        );

        await Assert.That(atSevenTenths).Count().IsEqualTo(1);
        await Assert.That(below).IsEmpty();
    }

    [Test]
    public async Task Fewer_than_three_foods_on_either_side_say_nothing()
    {
        var thin = Find(
            Recipe("Banana bread", ["flour", "sugar"]),
            Recipe("Grandmas banana bread", ["flour", "sugar"])
        );
        var oneSide = Find(
            Recipe("Banana bread", Five),
            Recipe("Grandmas banana bread", ["flour", "sugar"])
        );

        await Assert.That(thin).IsEmpty();
        await Assert.That(oneSide).IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_looks_like_another_through_a_third_joins_the_group_and_each_reason_is_listed_once_in_order()
    {
        var a = Recipe("Banana bread", ["banana"], "https://kitchen.example/bb");
        var b = Recipe("Dinner", ["rice"], "https://kitchen.example/bb");
        var c = Recipe("Dinner", ["rice"]);
        var d = Recipe("Dinner", ["rice"]);

        var groups = Find(a, b, c, d);

        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert
            .That(groups[0].RecipeIds)
            .IsEquivalentTo(Ids(a, b, c, d), CollectionOrdering.Matching);
        await Assert
            .That(groups[0].Reasons)
            .IsEquivalentTo(
                [LookalikeReason.SameSource, LookalikeReason.MatchingNames],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Groups_come_in_the_order_of_their_first_recipe_and_so_do_the_recipes_in_each()
    {
        var pie1 = Recipe("Apple pie");
        var soup1 = Recipe("Lentil soup");
        var other = Recipe("Salad");
        var pie2 = Recipe("Apple pie");
        var soup2 = Recipe("Lentil soup");
        var pie3 = Recipe("Apple pie");

        var groups = Find(pie1, soup1, other, pie2, soup2, pie3);

        await Assert.That(groups).Count().IsEqualTo(2);
        await Assert
            .That(groups[0].RecipeIds)
            .IsEquivalentTo(Ids(pie1, pie2, pie3), CollectionOrdering.Matching);
        await Assert
            .That(groups[1].RecipeIds)
            .IsEquivalentTo(Ids(soup1, soup2), CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_order_given_wins_over_the_order_the_fingerprints_come_in()
    {
        var x = Recipe("Apple pie");
        var y = Recipe("Salad");
        var z = Recipe("Apple pie");

        var groups = CookbookDuplicates.Find([z.Id, y.Id, x.Id], [x, y, z]);

        await Assert
            .That(groups.Single().RecipeIds)
            .IsEquivalentTo([z.Id, x.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_with_no_fingerprint_is_left_out_and_fewer_than_two_recipes_are_no_group()
    {
        var a = Recipe("Apple pie");

        await Assert.That(CookbookDuplicates.Find([a.Id, Guid.NewGuid()], [a])).IsEmpty();
        await Assert.That(CookbookDuplicates.Find([], [])).IsEmpty();
    }
}
