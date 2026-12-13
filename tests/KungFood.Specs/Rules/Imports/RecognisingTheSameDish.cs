using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class RecognisingTheSameDish
{
    private static readonly string[] Pancakes = ["flour", "milk", "eggs", "butter", "sugar"];

    [Test]
    [Arguments("Buttermilk Pancakes", "buttermilk pancakes")]
    [Arguments("Buttermilk Pancakes", "The Best Buttermilk Pancakes Recipe")]
    [Arguments("Easy Buttermilk Pancakes", "Buttermilk Pancakes")]
    [Arguments("Crème Brûlée Pancakes", "Creme Brulee Pancakes")]
    [Arguments("Grandma's Buttermilk Pancakes", "Grandmas Buttermilk Pancakes")]
    [Arguments("Buttermilk  Pancakes!!", "buttermilk, pancakes")]
    [Arguments(
        "Fluffy Buttermilk Pancakes With Maple Syrup",
        "Fluffy Buttermilk Pancakes With Maple"
    )]
    public async Task Titles_that_say_the_same_thing_count_as_the_same_title(string a, string b)
    {
        await Assert.That(ContentSimilarity.AreSimilar(a, Pancakes, b, Pancakes)).IsTrue();
    }

    [Test]
    [Arguments("Buttermilk Pancakes", "Buttermilk Waffles")]
    [Arguments("Buttermilk Pancakes", "Blueberry Pancakes")]
    [Arguments("Pancakes", "Pancake Muffins")]
    [Arguments("Buttermilk Pancakes", "Buttermilk Pancakes With Blueberry Compote")]
    [Arguments("The Best Recipe", "Easy")]
    [Arguments("", "Buttermilk Pancakes")]
    public async Task Titles_that_name_different_dishes_do_not_match_even_with_the_same_foods(
        string a,
        string b
    )
    {
        await Assert.That(ContentSimilarity.AreSimilar(a, Pancakes, b, Pancakes)).IsFalse();
    }

    [Test]
    [Arguments("Flour,MILK,egg,butter,sugar")]
    [Arguments("flour,milk,eggs,butter,sugar,salt")]
    [Arguments("flour,milk,eggs,butter,sugar,baking powder,salt")]
    public async Task Foods_that_are_nearly_the_same_set_match(string foodList)
    {
        var foods = foodList.Split(',');
        await Assert
            .That(
                ContentSimilarity.AreSimilar(
                    "Buttermilk Pancakes",
                    Pancakes,
                    "Buttermilk Pancakes",
                    foods
                )
            )
            .IsTrue();
    }

    [Test]
    [Arguments("flour,milk,eggs,butter,vanilla,salt,oil")]
    [Arguments("flour,milk,eggs")]
    [Arguments("rice,beans,onion,garlic,cumin")]
    [Arguments("")]
    public async Task Foods_that_are_a_different_set_do_not_match_even_under_the_same_title(
        string foodList
    )
    {
        var foods = foodList.Split(',', StringSplitOptions.RemoveEmptyEntries);
        await Assert
            .That(
                ContentSimilarity.AreSimilar(
                    "Buttermilk Pancakes",
                    Pancakes,
                    "Buttermilk Pancakes",
                    foods
                )
            )
            .IsFalse();
    }

    [Test]
    public async Task A_recipe_with_fewer_than_three_foods_never_matches_by_content()
    {
        string[] two = ["flour", "water"];

        await Assert
            .That(ContentSimilarity.AreSimilar("Flatbread", two, "Flatbread", two))
            .IsFalse();
    }

    [Test]
    public async Task Plural_and_singular_spellings_of_a_food_are_one_food()
    {
        string[] plural = ["tomatoes", "onions", "berries", "peaches", "eggs"];
        string[] singular = ["tomato", "onion", "berry", "peach", "egg"];

        await Assert
            .That(ContentSimilarity.AreSimilar("Salsa", plural, "Salsa", singular))
            .IsTrue();
    }
}
