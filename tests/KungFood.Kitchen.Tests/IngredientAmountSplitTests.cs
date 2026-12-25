namespace KungFood.Kitchen.Tests;

public class IngredientAmountSplitTests
{
    [Test]
    [Arguments("2 cups red lentils", "2 cups", "red lentils")]
    [Arguments("½ tsp salt", "½ tsp", "salt")]
    [Arguments("1-2 onions, chopped", "1-2", "onions, chopped")]
    [Arguments("400g flour", "400g", "flour")]
    [Arguments("1 1/2 cups milk", "1 1/2 cups", "milk")]
    [Arguments("1 to 2 tbsp oil", "1 to 2 tbsp", "oil")]
    [Arguments("2 – 3 cloves garlic", "2 – 3", "cloves garlic")]
    [Arguments("1⁄2 cup sugar", "1⁄2 cup", "sugar")]
    [Arguments("2 fl oz of rum", "2 fl oz", "of rum")]
    [Arguments("1 (14 oz) can tomatoes", "1", "(14 oz) can tomatoes")]
    [Arguments("2 x 400g tins tomatoes", "2", "x 400g tins tomatoes")]
    [Arguments("2 red/green peppers", "2", "red/green peppers")]
    [Arguments("4 tbsp butter/55g", "4 tbsp", "butter/55g")]
    [Arguments("1 can/tin tomatoes, 1/2 drained", "1", "can/tin tomatoes, 1/2 drained")]
    [Arguments("  2\tcups   plain flour ", "2 cups", "plain flour")]
    public async Task A_line_is_cut_after_its_amount_and_reads_as_it_was_written(
        string line,
        string amount,
        string rest
    )
    {
        await Assert
            .That(IngredientLineParser.SplitAmount(line))
            .IsEqualTo(new AmountSplit(amount, rest, Spaced: true));
    }

    [Test]
    public async Task No_space_is_added_where_the_line_had_none()
    {
        await Assert
            .That(IngredientLineParser.SplitAmount("1 cup(packed) brown sugar"))
            .IsEqualTo(new AmountSplit("1 cup", "(packed) brown sugar"));
    }

    [Test]
    [Arguments("Salt and pepper")]
    [Arguments("2% milk")]
    [Arguments("2 % milk")]
    [Arguments("8-inch tortillas")]
    [Arguments("500 ml/2 cups milk")]
    [Arguments("2 cups/500 ml milk")]
    [Arguments("2 cups / 500 ml milk")]
    [Arguments("8 fl oz/250ml milk")]
    [Arguments("8 oz/.5 lb beef")]
    [Arguments("1 stick/½ cup butter")]
    [Arguments("2 cups")]
    [Arguments("400gflour")]
    [Arguments("1/0 cup flour")]
    [Arguments("")]
    public async Task A_line_with_no_amount_to_set_apart_is_left_whole(string line)
    {
        await Assert
            .That(IngredientLineParser.SplitAmount(line))
            .IsEqualTo(new AmountSplit(null, line));
    }
}
