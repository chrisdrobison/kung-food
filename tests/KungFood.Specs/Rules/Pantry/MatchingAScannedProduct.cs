using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;

namespace KungFood.Specs.Rules.Pantry;

public class MatchingAScannedProduct
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("chickpea", "Chickpea", [], FoodCategory.Legume, FoodAisle.CannedAndJarred),
        new Food(
            "canned-chickpea",
            "Canned chickpea",
            ["canned chickpeas"],
            FoodCategory.Legume,
            FoodAisle.CannedAndJarred
        ),
        new Food("rolled-oats", "Rolled oats", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
    ]);

    [Test]
    public async Task The_most_specific_category_that_names_a_food_wins()
    {
        var product = new ScannedProduct(
            "Brand Chickpeas",
            null,
            ["en:plant-based-foods", "en:legumes", "en:chickpeas", "en:canned-chickpeas"]
        );

        var match = BarcodeProductMatcher.MatchProduct(product, Catalogue);

        await Assert.That(match.Food!.Id).IsEqualTo("canned-chickpea");
        await Assert.That(match.ProductName).IsEqualTo("Brand Chickpeas");
    }

    [Test]
    public async Task A_category_in_another_language_is_not_read_and_the_names_are_tried_next()
    {
        var product = new ScannedProduct(
            "Quaker",
            "Rolled oats",
            ["en:plant-based-foods", "fr:flocons-d-avoine"]
        );

        var match = BarcodeProductMatcher.MatchProduct(product, Catalogue);

        await Assert.That(match.Food!.Id).IsEqualTo("rolled-oats");
    }

    [Test]
    public async Task The_product_name_is_tried_after_the_generic_name()
    {
        var product = new ScannedProduct("Chickpeas", "Mystery tin", []);

        var match = BarcodeProductMatcher.MatchProduct(product, Catalogue);

        await Assert.That(match.Food!.Id).IsEqualTo("chickpea");
    }

    [Test]
    public async Task When_nothing_matches_there_is_no_food_and_the_product_name_is_cleaned_to_60_characters()
    {
        var product = new ScannedProduct(
            "  Zesty <b>Pickle</b>   Surprise! " + new string('x', 80),
            "Pickle surprise",
            ["en:snacks"]
        );

        var match = BarcodeProductMatcher.MatchProduct(product, Catalogue);

        await Assert.That(match.Food).IsNull();
        await Assert.That(match.ProductName!.Length).IsLessThanOrEqualTo(60);
        await Assert.That(match.ProductName).StartsWith("Zesty bPickleb Surprise xxx");
    }

    [Test]
    public async Task A_product_with_no_usable_name_has_no_product_name()
    {
        var match = BarcodeProductMatcher.MatchProduct(
            new ScannedProduct(" !? ", null, []),
            Catalogue
        );

        await Assert.That(match.Food).IsNull();
        await Assert.That(match.ProductName).IsNull();
    }
}
