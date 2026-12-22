using KungFood.Domain.Accounts;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;

namespace KungFood.Specs.Rules.Eaters;

public class EaterDetails
{
    [Test]
    public async Task A_name_is_trimmed()
    {
        await Assert.That(EaterRules.CleanName("  Robin ")).IsEqualTo("Robin");
        await Assert.That(EaterRules.CleanName(null)).IsEqualTo("");
    }

    [Test]
    public async Task Flags_are_kept_once_in_order()
    {
        var flags = EaterRules.CleanFlags([
            DietaryFlag.NutFree,
            DietaryFlag.Vegan,
            DietaryFlag.Vegan,
        ]);

        await Assert.That(string.Join(",", flags)).IsEqualTo("Vegan,NutFree");
    }

    [Test]
    public async Task A_member_is_an_eater_with_their_own_id_and_the_flags_and_foods_kept_for_them()
    {
        var sam = new Member(Guid.NewGuid(), "Sam", HouseholdRole.Owner);
        var kept = new Eater(sam.AccountId, "ignored", sam.AccountId, [DietaryFlag.Vegan])
        {
            FoodExclusions = [new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)],
        };

        var withNothingKept = Eater.FromMember(sam, null);
        var withFlags = Eater.FromMember(sam, kept);

        await Assert.That(withNothingKept.Id).IsEqualTo(sam.AccountId);
        await Assert.That(withNothingKept.AccountId).IsEqualTo(sam.AccountId);
        await Assert.That(withNothingKept.Name).IsEqualTo("Sam");
        await Assert.That(withNothingKept.DietaryFlags).IsEmpty();
        await Assert.That(withNothingKept.FoodExclusions).IsEmpty();
        await Assert.That(withFlags.Name).IsEqualTo("Sam");
        await Assert.That(withFlags.DietaryFlags).IsEquivalentTo([DietaryFlag.Vegan]);
        await Assert
            .That(withFlags.FoodExclusions.Select(f => f.FoodId))
            .IsEquivalentTo(["peanut"]);
    }

    [Test]
    public async Task Members_come_first_then_the_other_eaters_by_name()
    {
        var sam = new Member(Guid.NewGuid(), "Sam", HouseholdRole.Owner);
        var alex = new Member(Guid.NewGuid(), "Alex", HouseholdRole.Member);
        var household = new Household(Guid.NewGuid(), "Test", [sam, alex]);
        var wren = new Eater(Guid.NewGuid(), "Wren", null, []);
        var ash = new Eater(Guid.NewGuid(), "Ash", null, []);

        var roster = EaterRules.BuildRoster(household, [wren, ash]);

        await Assert
            .That(string.Join(",", roster.Select(e => e.Name)))
            .IsEqualTo("Sam,Alex,Ash,Wren");
    }
}
