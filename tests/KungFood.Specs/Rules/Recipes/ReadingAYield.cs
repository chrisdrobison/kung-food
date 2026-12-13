using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Recipes;

public class ReadingAYield
{
    private static string Describe(RecipeYield? yield) =>
        yield is null
            ? "none"
            : $"{(yield.Amount is { } a ? a.ToString() : "-")}{(yield.AmountTo is { } t ? $"..{t}" : "")} | {yield.Unit ?? "-"}";

    [Test]
    [Arguments("Serves 6", "6 | servings")]
    [Arguments("serves 6", "6 | servings")]
    [Arguments("6 servings", "6 | servings")]
    [Arguments("Makes 24 cookies", "24 | cookies")]
    [Arguments("Yield: 4-6", "4..6 | -")]
    [Arguments("Yield: 4–6 servings", "4..6 | servings")]
    [Arguments("4 to 6 servings", "4..6 | servings")]
    [Arguments("Serves 4 - 6", "4..6 | servings")]
    [Arguments("1 1/2 dozen", "3/2 | dozen")]
    [Arguments("1 1/2 dozen cookies", "3/2 | dozen cookies")]
    [Arguments("2.5 servings", "5/2 | servings")]
    [Arguments("1½ cups", "3/2 | cups")]
    [Arguments("6", "6 | -")]
    [Arguments("Makes 6", "6 | -")]
    [Arguments("Serves 6.", "6 | servings")]
    [Arguments("Yield: 1 loaf", "1 | loaf")]
    [Arguments("  makes   12   muffins  ", "12 | muffins")]
    [Arguments("6 servings (about 1 cup each)", "6 | servings (about 1 cup each)")]
    public async Task A_yield_with_a_number_up_front_is_read_exactly(string text, string expected)
    {
        await Assert.That(Describe(YieldReader.Read(text))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("one 9-inch pie", "- | one 9-inch pie")]
    [Arguments("1 9-inch pie", "- | 1 9-inch pie")]
    [Arguments("Makes 1 (9-inch) pie", "- | Makes 1 (9-inch) pie")]
    [Arguments("9 inch pie", "- | 9 inch pie")]
    [Arguments("two dozen", "- | two dozen")]
    [Arguments("a dozen", "- | a dozen")]
    [Arguments("about 6 servings", "- | about 6 servings")]
    [Arguments("Makes 2 dozen 3-inch cookies", "- | Makes 2 dozen 3-inch cookies")]
    [Arguments("Serves 4 as a main, 8 as a side", "- | Serves 4 as a main, 8 as a side")]
    [Arguments("0 servings", "- | 0 servings")]
    [Arguments("6-4 servings", "- | 6-4 servings")]
    [Arguments("Serves a crowd", "- | Serves a crowd")]
    [Arguments("Makes enough for the week", "- | Makes enough for the week")]
    [Arguments("Yield: one 9-inch pie", "- | one 9-inch pie")]
    public async Task A_yield_that_cannot_be_read_with_confidence_keeps_its_words_and_has_no_amount(
        string text,
        string expected
    )
    {
        await Assert.That(Describe(YieldReader.Read(text))).IsEqualTo(expected);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("Yield:")]
    public async Task Nothing_to_read_is_no_yield(string? text)
    {
        await Assert.That(YieldReader.Read(text)).IsNull();
    }

    [Test]
    public async Task Words_too_long_to_keep_are_no_yield()
    {
        await Assert
            .That(YieldReader.Read(new string('x', RecipeRules.YieldUnitMaxLength + 1)))
            .IsNull();
    }

    [Test]
    public async Task A_huge_amount_is_kept_as_words()
    {
        await Assert
            .That(Describe(YieldReader.Read("99999999999 servings")))
            .IsEqualTo("- | 99999999999 servings");
    }
}
