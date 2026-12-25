using KungFood.Domain.Admin;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Admin;

public class ChoosingHouseholdsToCheck
{
    [Test]
    public async Task Reached_comes_before_close_before_suspended_each_by_name_then_id_and_fine_ones_are_left_out()
    {
        var first = new Guid("00000000-0000-0000-0000-000000000001");
        var second = new Guid("00000000-0000-0000-0000-000000000002");

        var chosen = HouseholdCheckRules.ChooseHouseholds([
            CreateUse("Suspended", suspended: true),
            CreateUse("Close to storage", stored: 95),
            CreateUse("Fine", spent: 1m, stored: 10),
            CreateUse("Twin", spent: 5m, id: second),
            CreateUse("Twin", spent: 5m, id: first),
            CreateUse("Full disk", spent: 4.5m, stored: 100),
            CreateUse("Close to budget", spent: 4.5m),
        ]);

        await Assert
            .That(chosen.Households.Select(h => h.Name))
            .IsEquivalentTo(
                ["Full disk", "Twin", "Twin", "Close to budget", "Close to storage", "Suspended"],
                CollectionOrdering.Matching
            );
        await Assert.That(chosen.Households[1].Id).IsEqualTo(first);
        await Assert.That(chosen.Total).IsEqualTo(6);
    }

    [Test]
    public async Task A_suspended_household_that_reached_a_limit_stands_once_with_the_suspended()
    {
        var chosen = HouseholdCheckRules.ChooseHouseholds([
            CreateUse("Aspen", suspended: true, spent: 5m),
            CreateUse("Birch", spent: 4.5m),
            CreateUse("alder", suspended: true),
        ]);

        await Assert
            .That(chosen.Households.Select(h => h.Name))
            .IsEquivalentTo(["Birch", "alder", "Aspen"], CollectionOrdering.Matching);
        await Assert.That(chosen.Total).IsEqualTo(3);
    }

    [Test]
    public async Task Only_the_first_10_are_answered_with_the_total_before_the_cut()
    {
        var chosen = HouseholdCheckRules.ChooseHouseholds(
            Enumerable.Range(1, 12).Select(n => CreateUse($"House {n:00}", spent: 5m))
        );

        await Assert.That(chosen.Households.Count).IsEqualTo(10);
        await Assert.That(chosen.Households[^1].Name).IsEqualTo("House 10");
        await Assert.That(chosen.Total).IsEqualTo(12);
    }

    private static HouseholdUse CreateUse(
        string name,
        bool suspended = false,
        decimal spent = 0m,
        long stored = 0,
        Guid? id = null
    ) => new(id ?? Guid.NewGuid(), name, suspended, spent, 5m, stored, 100);
}
