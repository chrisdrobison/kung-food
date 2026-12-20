using KungFood.Domain.Models;

namespace KungFood.Specs.Rules.Models;

public class ModelBudgetAmounts
{
    [Test]
    [Arguments("0")]
    [Arguments("0.01")]
    [Arguments("1")]
    [Arguments("2.50")]
    [Arguments("9999.99")]
    [Arguments("10000")]
    public async Task An_amount_from_zero_to_ten_thousand_dollars_in_whole_cents_is_valid(
        string usd
    ) => await Assert.That(ModelBudget.IsValidAmount(decimal.Parse(usd))).IsTrue();

    [Test]
    [Arguments("-1")]
    [Arguments("-0.01")]
    [Arguments("10000.01")]
    [Arguments("1.005")]
    [Arguments("0.001")]
    public async Task An_amount_below_zero_above_ten_thousand_or_in_fractions_of_a_cent_is_not(
        string usd
    ) => await Assert.That(ModelBudget.IsValidAmount(decimal.Parse(usd))).IsFalse();
}
