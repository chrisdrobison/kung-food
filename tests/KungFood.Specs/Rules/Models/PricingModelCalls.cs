using KungFood.Domain.Models;

namespace KungFood.Specs.Rules.Models;

public class PricingModelCalls
{
    [Test]
    public async Task Cost_is_computed_exactly_with_decimals_from_the_configured_prices()
    {
        var price = new ModelPrice(0.1m, 0.2m);

        await Assert.That(price.CalculateCost(1, 0)).IsEqualTo(0.0000001m);
        await Assert.That(price.CalculateCost(3_000_000, 0)).IsEqualTo(0.3m);
        await Assert.That(price.CalculateCost(1_000_000, 1_000_000)).IsEqualTo(0.3m);
        await Assert.That(price.CalculateCost(0, 0)).IsEqualTo(0m);
        await Assert.That(new ModelPrice(0m, 0m).CalculateCost(9_000_000, 9_000_000)).IsEqualTo(0m);
    }
}
