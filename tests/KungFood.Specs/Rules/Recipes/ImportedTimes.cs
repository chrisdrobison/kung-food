using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Recipes;

public class ImportedTimes
{
    [Test]
    [Arguments(null, null)]
    [Arguments(0L, null)]
    [Arguments(-30L, null)]
    [Arguments(1L, 1)]
    [Arguments(60L, 1)]
    [Arguments(61L, 2)]
    [Arguments(900L, 15)]
    [Arguments(901L, 16)]
    [Arguments(604800L, 10080)]
    [Arguments(604801L, null)]
    public async Task An_imports_seconds_round_up_to_the_next_whole_minute(
        long? seconds,
        int? minutes
    )
    {
        await Assert.That(RecipeRules.MinutesFromSeconds(seconds)).IsEqualTo(minutes);
    }
}
