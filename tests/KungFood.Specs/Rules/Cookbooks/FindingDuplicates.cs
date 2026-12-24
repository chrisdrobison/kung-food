using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Cookbooks;

public class FindingDuplicates
{
    private static readonly string[] Five = ["flour", "sugar", "egg", "butter", "milk"];

    private static RecipeFingerprint CreateRecipe(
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

    private static Guid[] GetIds(params RecipeFingerprint[] recipes) =>
        [.. recipes.Select(r => r.Id)];

    [Test]
    public async Task Two_recipes_saved_from_one_page_are_a_group_however_the_address_is_spelled_and_whatever_they_are_called()
    {
        var a = CreateRecipe("Pie", source: "https://www.kitchen.example/pie/?ref=home");
        var b = CreateRecipe("Dinner", source: "http://kitchen.example/pie");

        var groups = Find(a, b);

        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert
            .That(groups[0].RecipeIds)
            .IsEquivalentTo(GetIds(a, b), CollectionOrdering.Matching);
        await Assert.That(groups[0].Reasons).IsEquivalentTo([LookalikeReason.SameSource]);
    }

    [Test]
    public async Task Recipes_with_no_source_or_with_different_pages_are_not_the_same_source()
    {
        var groups = Find(
            CreateRecipe("Pie", source: "https://kitchen.example/pie"),
            CreateRecipe("Stew", source: "https://kitchen.example/stew"),
            CreateRecipe("Soup"),
            CreateRecipe("Salad")
        );

        await Assert.That(groups).IsEmpty();
    }

    [Test]
    public async Task Titles_with_the_same_words_match_whatever_the_foods()
    {
        var a = CreateRecipe("Banana bread", Five);
        var b = CreateRecipe("Easy Banana Bread", ["banana", "walnut", "rum"]);

        var groups = Find(a, b);

        await Assert
            .That(groups.Select(g => g.Reasons.Single()))
            .IsEquivalentTo([LookalikeReason.MatchingNames]);
    }

    [Test]
    public async Task Blank_titles_and_titles_of_only_dropped_words_never_match()
    {
        var groups = Find(
            CreateRecipe(""),
            CreateRecipe("  "),
            CreateRecipe("The Best Easy Recipe"),
            CreateRecipe("A")
        );

        await Assert.That(groups).IsEmpty();
    }

    [Test]
    public async Task Titles_that_share_enough_words_and_foods_are_similar()
    {
        var a = CreateRecipe("Banana bread", Five);
        var b = CreateRecipe("Grandmas banana bread", Five);

        var groups = Find(a, b);

        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert.That(groups[0].Reasons).IsEquivalentTo([LookalikeReason.SimilarContent]);
    }

    [Test]
    public async Task Title_words_at_one_half_are_similar_and_below_it_are_not()
    {
        var atHalf = Find(
            CreateRecipe("Lemon cake", Five),
            CreateRecipe("Lemon cake with glaze", Five)
        );
        var below = Find(
            CreateRecipe("Lemon cake", Five),
            CreateRecipe("Lemon cake with poppy seed", Five)
        );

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
            CreateRecipe("Banana bread", [.. seven, "x1"]),
            CreateRecipe("Grandmas banana bread", [.. seven, "y1", "y2"])
        );
        var below = Find(
            CreateRecipe("Banana bread", [.. six, "x1", "x2"]),
            CreateRecipe("Grandmas banana bread", [.. six, "y1", "y2"])
        );

        await Assert.That(atSevenTenths).Count().IsEqualTo(1);
        await Assert.That(below).IsEmpty();
    }

    [Test]
    public async Task Fewer_than_three_foods_on_either_side_say_nothing()
    {
        var thin = Find(
            CreateRecipe("Banana bread", ["flour", "sugar"]),
            CreateRecipe("Grandmas banana bread", ["flour", "sugar"])
        );
        var oneSide = Find(
            CreateRecipe("Banana bread", Five),
            CreateRecipe("Grandmas banana bread", ["flour", "sugar"])
        );

        await Assert.That(thin).IsEmpty();
        await Assert.That(oneSide).IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_looks_like_another_through_a_third_joins_the_group_and_each_reason_is_listed_once_in_order()
    {
        var a = CreateRecipe("Banana bread", ["banana"], "https://kitchen.example/bb");
        var b = CreateRecipe("Dinner", ["rice"], "https://kitchen.example/bb");
        var c = CreateRecipe("Dinner", ["rice"]);
        var d = CreateRecipe("Dinner", ["rice"]);

        var groups = Find(a, b, c, d);

        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert
            .That(groups[0].RecipeIds)
            .IsEquivalentTo(GetIds(a, b, c, d), CollectionOrdering.Matching);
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
        var pie1 = CreateRecipe("Apple pie");
        var soup1 = CreateRecipe("Lentil soup");
        var other = CreateRecipe("Salad");
        var pie2 = CreateRecipe("Apple pie");
        var soup2 = CreateRecipe("Lentil soup");
        var pie3 = CreateRecipe("Apple pie");

        var groups = Find(pie1, soup1, other, pie2, soup2, pie3);

        await Assert.That(groups).Count().IsEqualTo(2);
        await Assert
            .That(groups[0].RecipeIds)
            .IsEquivalentTo(GetIds(pie1, pie2, pie3), CollectionOrdering.Matching);
        await Assert
            .That(groups[1].RecipeIds)
            .IsEquivalentTo(GetIds(soup1, soup2), CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_order_given_wins_over_the_order_the_fingerprints_come_in()
    {
        var x = CreateRecipe("Apple pie");
        var y = CreateRecipe("Salad");
        var z = CreateRecipe("Apple pie");

        var groups = CookbookDuplicates.Find([z.Id, y.Id, x.Id], [x, y, z]);

        await Assert
            .That(groups.Single().RecipeIds)
            .IsEquivalentTo([z.Id, x.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_with_no_fingerprint_is_left_out_and_fewer_than_two_recipes_are_no_group()
    {
        var a = CreateRecipe("Apple pie");

        await Assert.That(CookbookDuplicates.Find([a.Id, Guid.NewGuid()], [a])).IsEmpty();
        await Assert.That(CookbookDuplicates.Find([], [])).IsEmpty();
    }

    [Test]
    public async Task A_pair_marked_as_different_is_never_linked_but_a_third_recipe_like_both_still_groups_them()
    {
        var a = CreateRecipe("Banana bread", Five);
        var b = CreateRecipe("Banana bread", Five);
        var c = CreateRecipe("Banana bread", Five);
        HashSet<RecipePair> different = [new(b.Id, a.Id)];

        await Assert.That(CookbookDuplicates.Find(GetIds(a, b), [a, b], different)).IsEmpty();
        var groups = CookbookDuplicates.Find(GetIds(a, b, c), [a, b, c], different);

        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert
            .That(groups[0].RecipeIds)
            .IsEquivalentTo(GetIds(a, b, c), CollectionOrdering.Matching);
    }
}
