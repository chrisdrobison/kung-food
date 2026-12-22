using KungFood.Kitchen;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class ShoppingEntriesOfTypedText
{
    [Test]
    public async Task A_food_the_catalogue_knows_is_named_as_the_catalogue_names_it_with_no_amount_and_no_recipe()
    {
        var entry = CreateTypedEntry("oat milk");

        await Assert.That(entry.FoodId).IsEqualTo("oat-milk");
        await Assert.That(entry.Text).IsEqualTo("Oat milk");
        await Assert.That(entry.Contribution.Quantity).IsNull();
        await Assert.That(entry.Contribution.RecipeId).IsNull();
        await Assert.That(entry.Contribution.RecipeTitle).IsNull();
    }

    [Test]
    public async Task The_line_is_trimmed_and_read_by_the_ingredient_line_parser_for_its_amount()
    {
        var entry = CreateTypedEntry("  2 lemons ");

        await Assert.That(entry.FoodId).IsEqualTo("lemon");
        await Assert.That(entry.Contribution.LineText).IsEqualTo("2 lemons");
        await Assert.That(entry.Contribution.Quantity).IsEqualTo(Quantity.Exact(new Rational(2)));
        await Assert.That(entry.Contribution.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_is_an_entry_of_no_food_named_as_typed()
    {
        var entry = CreateTypedEntry("unicorn glitter");

        await Assert.That(entry.FoodId).IsNull();
        await Assert.That(entry.Text).IsEqualTo("unicorn glitter");
    }
}
