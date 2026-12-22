using KungFood.Domain.Households;

namespace KungFood.Specs.Rules.Households;

public class HouseholdOwnerRules
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();

    private static Household CreateHousehold(HouseholdRole benRole) =>
        new(
            Guid.NewGuid(),
            "Home",
            [new Member(Ana, "Ana", HouseholdRole.Owner), new Member(Ben, "Ben", benRole)]
        );

    [Test]
    public async Task Making_a_member_an_owner_changes_only_that_role()
    {
        var household = CreateHousehold(HouseholdRole.Member);

        var made = household.WithOwner(Ben);

        await Assert.That(made.IsOwnedBy(Ben)).IsTrue();
        await Assert.That(made.IsOwnedBy(Ana)).IsTrue();
        await Assert.That(made.Members.Select(m => m.AccountId)).IsEquivalentTo(new[] { Ana, Ben });
        await Assert.That(made.Name).IsEqualTo(household.Name);
    }

    [Test]
    public async Task Stepping_down_makes_the_owner_a_member_and_leaves_the_others()
    {
        var household = CreateHousehold(HouseholdRole.Owner);

        var stepped = household.WithOwnerSteppedDown(Ana);

        await Assert.That(stepped.IsOwnedBy(Ana)).IsFalse();
        await Assert
            .That(stepped.Members.Single(m => m.AccountId == Ana).Role)
            .IsEqualTo(HouseholdRole.Member);
        await Assert.That(stepped.IsOwnedBy(Ben)).IsTrue();
    }
}
