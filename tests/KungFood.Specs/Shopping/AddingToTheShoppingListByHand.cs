using KungFood.Application.Shopping;
using KungFood.Domain.Foods;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Shopping;

public class AddingToTheShoppingListByHand
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    [Test]
    public async Task A_food_the_catalogue_knows_appears_under_its_aisle()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var added = await AddByHand(system, sam, "oat milk");

        var aisle = added.Value.Aisles.Single();
        await Assert.That(aisle.Aisle).IsEqualTo(FoodAisle.Beverages);
        await Assert.That(aisle.Items.Single().Item.FoodId).IsEqualTo("oat-milk");
        await Assert.That(aisle.Items.Single().Item.Text).IsEqualTo("Oat milk");
        await Assert.That(aisle.Items.Single().Amount.Parts).IsEmpty();
        await Assert.That(aisle.Items.Single().Item.Contributions.Single().RecipeId).IsNull();
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_is_a_plain_item_after_every_aisle()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        await AddByHand(system, sam, "unicorn glitter");
        var added = await AddByHand(system, sam, "oat milk");

        await Assert
            .That(AisleNames(added.Value))
            .IsEquivalentTo(["Beverages", "none"], CollectionOrdering.Matching);
        await Assert.That(added.Value.Aisles.Last().Aisle).IsNull();
        var plain = added.Value.Aisles.Last().Items.Single();
        await Assert.That(plain.Item.FoodId).IsNull();
        await Assert.That(plain.Item.Text).IsEqualTo("unicorn glitter");
    }

    [Test]
    public async Task The_line_is_read_by_the_ingredient_line_parser_for_its_amount()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var added = await AddByHand(system, sam, "  2 lemons ");

        var lemons = ItemFor(added.Value, "lemon");
        await Assert.That(lemons.Item.Contributions.Single().LineText).IsEqualTo("2 lemons");
        await Assert.That(lemons.Amount.Parts.Single()).IsEqualTo(Quantity.Exact(new Rational(2)));
        await Assert.That(added.Value.Aisles.Single().Aisle).IsEqualTo(FoodAisle.Produce);
    }

    [Test]
    public async Task A_line_of_a_food_already_on_the_list_joins_that_item()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pie = await MakeRecipe(system, sam, "Pie", Line("2 lemons", 2, null, "lemon"));
        await AddRecipe(system, sam, pie);

        var added = await AddByHand(system, sam, "3 lemons");

        var lemons = ItemFor(added.Value, "lemon");
        await Assert.That(Items(added.Value).Count).IsEqualTo(1);
        await Assert.That(lemons.Amount.Parts.Single()).IsEqualTo(Quantity.Exact(new Rational(5)));
        await Assert.That(lemons.Item.Contributions.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_plain_item_added_twice_is_two_items()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        await AddByHand(system, sam, "unicorn glitter");
        var added = await AddByHand(system, sam, "unicorn glitter");

        await Assert.That(Items(added.Value).Count).IsEqualTo(2);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Text_that_is_missing_is_refused(string? text)
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var added = await AddByHand(system, sam, text);

        await Assert.That(added.HasError<ShoppingTextInvalid>()).IsTrue();
        await Assert
            .That(added.Errors.OfType<ShoppingTextInvalid>().Single().Problem)
            .IsEqualTo(ShoppingTextProblem.Missing);
        await Assert.That((await Listed(system, sam)).Aisles).IsEmpty();
    }

    [Test]
    public async Task Text_that_is_too_long_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var added = await AddByHand(
            system,
            sam,
            new string('a', ShoppingListRules.TextMaxLength + 1)
        );

        await Assert
            .That(added.Errors.OfType<ShoppingTextInvalid>().Single().Problem)
            .IsEqualTo(ShoppingTextProblem.TooLong);
    }
}
