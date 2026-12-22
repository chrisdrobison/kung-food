using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Foods;

public class MatchingFoods
{
    private static readonly FoodCatalogue Catalogue = FoodSeed.BuildCatalogue();

    private static string? MatchFoodId(string? foodText) => Catalogue.Match(foodText)?.Id;

    private static string? MatchLineFoodId(string line) =>
        Catalogue.Match(IngredientLineParser.Parse(line).Food)?.Id;

    [Test]
    public async Task A_name_of_a_food_is_that_food()
    {
        await Assert.That(MatchFoodId("butter")).IsEqualTo("butter");
        await Assert.That(MatchFoodId("Green onion")).IsEqualTo("green-onion");
    }

    [Test]
    public async Task Another_name_of_a_food_is_that_food_in_US_and_UK_words()
    {
        await Assert.That(MatchFoodId("scallions")).IsEqualTo("green-onion");
        await Assert.That(MatchFoodId("spring onions")).IsEqualTo("green-onion");
        await Assert.That(MatchFoodId("coriander leaves")).IsEqualTo("cilantro");
        await Assert.That(MatchFoodId("cilantro")).IsEqualTo("cilantro");
        await Assert.That(MatchFoodId("aubergine")).IsEqualTo("eggplant");
        await Assert.That(MatchFoodId("courgettes")).IsEqualTo("zucchini");
        await Assert.That(MatchFoodId("icing sugar")).IsEqualTo("powdered-sugar");
    }

    [Test]
    public async Task Case_accents_and_plurals_do_not_matter()
    {
        await Assert.That(MatchFoodId("TOMATOES")).IsEqualTo("tomato");
        await Assert.That(MatchFoodId("jalapeño peppers")).IsEqualTo("jalapeno");
        await Assert.That(MatchFoodId("crème fraîche")).IsEqualTo("creme-fraiche");
        await Assert.That(MatchFoodId("berries")).IsNull();
        await Assert.That(MatchFoodId("strawberries")).IsEqualTo("strawberry");
        await Assert.That(MatchFoodId("peaches")).IsEqualTo("peach");
        await Assert.That(MatchFoodId("potatoes")).IsEqualTo("potato");
        await Assert.That(MatchFoodId("cranberry")).IsEqualTo("cranberry");
        await Assert.That(MatchFoodId("bay leaves")).IsEqualTo("bay-leaf");
    }

    [Test]
    public async Task Descriptors_that_do_not_change_the_food_are_ignored()
    {
        await Assert.That(MatchFoodId("unsalted butter")).IsEqualTo("butter");
        await Assert.That(MatchFoodId("fresh basil leaves")).IsEqualTo("basil");
        await Assert.That(MatchFoodId("large eggs")).IsEqualTo("egg");
        await Assert.That(MatchFoodId("finely chopped fresh parsley")).IsEqualTo("parsley");
        await Assert
            .That(MatchFoodId("boneless skinless chicken breasts"))
            .IsEqualTo("chicken-breast");
        await Assert.That(MatchFoodId("freshly ground black pepper")).IsEqualTo("black-pepper");
        await Assert.That(MatchFoodId("extra-virgin olive oil")).IsEqualTo("olive-oil");
    }

    [Test]
    public async Task A_trailing_phrase_and_a_parenthetical_are_ignored()
    {
        await Assert.That(MatchFoodId("kosher salt to taste")).IsEqualTo("kosher-salt");
        await Assert.That(MatchFoodId("parsley, for garnish")).IsEqualTo("parsley");
        await Assert.That(MatchFoodId("butter (1 stick)")).IsEqualTo("butter");
        await Assert.That(MatchFoodId("olive oil for frying")).IsEqualTo("olive-oil");
    }

    [Test]
    [Arguments("brown sugar", "brown-sugar")]
    [Arguments("light brown sugar", "brown-sugar")]
    [Arguments("coconut milk", "coconut-milk")]
    [Arguments("peanut butter", "peanut-butter")]
    [Arguments("chicken stock", "chicken-stock")]
    [Arguments("chicken broth", "chicken-stock")]
    [Arguments("almond milk", "almond-milk")]
    [Arguments("sweet potatoes", "sweet-potato")]
    [Arguments("cream of tartar", "cream-of-tartar")]
    [Arguments("sour cream", "sour-cream")]
    [Arguments("black pepper", "black-pepper")]
    [Arguments("red onion", "red-onion")]
    public async Task The_longest_name_wins(string text, string expected)
    {
        await Assert.That(MatchFoodId(text)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("pepper")]
    [Arguments("salt and pepper")]
    [Arguments("salt & pepper")]
    [Arguments("butter or margarine")]
    [Arguments("oil")]
    [Arguments("chicken")]
    [Arguments("beef")]
    [Arguments("cheese")]
    [Arguments("hot peppers")]
    [Arguments("large")]
    [Arguments("fresh")]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("a handful")]
    [Arguments("magic dust")]
    [Arguments("chicken pot pie filling")]
    public async Task When_in_doubt_nothing_matches(string text)
    {
        await Assert.That(MatchFoodId(text)).IsNull();
    }

    [Test]
    public async Task A_missing_food_text_matches_nothing()
    {
        await Assert.That(MatchFoodId(null)).IsNull();
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_matches_nothing_rather_than_a_nearby_food()
    {
        await Assert.That(MatchFoodId("vegan chicken stock")).IsNull();
        await Assert.That(MatchFoodId("milk chocolate truffles")).IsNull();
        await Assert.That(MatchFoodId("brown butter sauce")).IsNull();
        await Assert.That(MatchFoodId("sugar snap")).IsEqualTo("sugar-snap-pea");
        await Assert.That(MatchFoodId("snap")).IsNull();
    }

    [Test]
    public async Task The_example_lines_of_the_issue_name_their_foods()
    {
        await Assert.That(MatchLineFoodId("1 cup unsalted butter, softened")).IsEqualTo("butter");
        await Assert.That(MatchLineFoodId("2 green onions, sliced")).IsEqualTo("green-onion");
        await Assert.That(MatchLineFoodId("1/4 cup fresh basil leaves, torn")).IsEqualTo("basil");
        await Assert.That(MatchLineFoodId("2 tbsp dragon scales")).IsNull();
    }

    [Test]
    public async Task A_catalogue_refuses_two_foods_with_the_same_name()
    {
        var one = new Food("a", "Scallion", [], FoodCategory.Vegetable, FoodAisle.Produce);
        var two = new Food(
            "b",
            "Green onion",
            ["scallions"],
            FoodCategory.Vegetable,
            FoodAisle.Produce
        );

        await Assert.That(() => new FoodCatalogue([one, two])).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_catalogue_finds_a_food_by_its_id()
    {
        await Assert.That(Catalogue.Find("green-onion")?.Name).IsEqualTo("Green onion");
        await Assert.That(Catalogue.Find("nope")).IsNull();
    }
}
