using KungFood.Domain.Shopping;
using static KungFood.Domain.Shopping.ShoppingListRules;

namespace KungFood.Specs.Rules.Shopping;

public class ShoppingTexts
{
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Text_that_is_missing_or_blank_is_refused_as_missing(string? typed)
    {
        await Assert.That(CleanText(typed)).IsNull();
        await Assert.That(FindTextProblem(typed)).IsEqualTo(ShoppingTextProblem.Missing);
    }

    [Test]
    public async Task Text_is_trimmed()
    {
        await Assert.That(CleanText("  2 lemons ")).IsEqualTo("2 lemons");
    }

    [Test]
    public async Task A_thousand_characters_are_the_most_counted_after_trimming()
    {
        var edge = new string('a', TextMaxLength);

        await Assert.That(FindTextProblem(edge)).IsNull();
        await Assert.That(FindTextProblem($"  {edge}  ")).IsNull();
        await Assert.That(FindTextProblem(edge + "a")).IsEqualTo(ShoppingTextProblem.TooLong);
    }
}
