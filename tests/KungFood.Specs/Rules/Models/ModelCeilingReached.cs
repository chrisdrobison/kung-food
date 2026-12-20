using KungFood.Domain.Models;

namespace KungFood.Specs.Rules.Models;

public class ModelCeilingReached
{
    [Test]
    [Arguments("19.99", false)]
    [Arguments("20", true)]
    [Arguments("20.01", true)]
    public async Task The_ceiling_is_reached_at_or_over_it(string spent, bool reached) =>
        await Assert.That(new ModelCeiling(20m).IsReached(decimal.Parse(spent))).IsEqualTo(reached);

    [Test]
    public async Task A_ceiling_of_zero_is_reached_with_nothing_spent() =>
        await Assert.That(new ModelCeiling(0m).IsReached(0m)).IsTrue();
}
