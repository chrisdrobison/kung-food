using KungFood.Domain.Accounts;
using KungFood.Domain.Households;

namespace KungFood.Specs.Rules.Households;

public class HouseholdNameRules
{
    [Test]
    public async Task A_name_is_trimmed_and_a_missing_one_is_empty()
    {
        await Assert.That(HouseholdRules.CleanName("  The Coles  ")).IsEqualTo("The Coles");
        await Assert.That(HouseholdRules.CleanName(null)).IsEqualTo("");
    }

    [Test]
    public async Task A_name_must_not_be_empty_or_longer_than_the_limit()
    {
        var longest = new string('a', HouseholdRules.NameMaxLength);

        await Assert
            .That(HouseholdRules.FindNameProblem(""))
            .IsEqualTo(HouseholdNameProblem.Missing);
        await Assert.That(HouseholdRules.FindNameProblem(longest)).IsNull();
        await Assert
            .That(HouseholdRules.FindNameProblem(longest + "a"))
            .IsEqualTo(HouseholdNameProblem.TooLong);
    }

    [Test]
    public async Task Renaming_keeps_the_members_and_cleans_the_name()
    {
        var owner = Guid.NewGuid();
        var household = new Household(
            Guid.NewGuid(),
            "Old",
            [new Member(owner, "Sam", HouseholdRole.Owner)]
        );

        var renamed = household.WithName("  New  ");

        await Assert.That(renamed.Name).IsEqualTo("New");
        await Assert.That(renamed.Id).IsEqualTo(household.Id);
        await Assert.That(renamed.Members).IsEquivalentTo(household.Members);
    }

    [Test]
    public async Task A_new_household_is_named_for_its_owner()
    {
        var owner = new Account(Guid.NewGuid(), "sam@example.com", "Sam");

        var household = Household.CreateStartingHousehold(
            owner,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch
        );

        await Assert.That(household.Name).IsEqualTo("Sam's household");
    }

    [Test]
    [Arguments(100)]
    [Arguments(89)]
    [Arguments(88)]
    public async Task A_new_household_name_fits_the_limit_however_long_the_owners_name_is(
        int length
    )
    {
        var owner = new Account(Guid.NewGuid(), "sam@example.com", new string('a', length));

        var household = Household.CreateStartingHousehold(
            owner,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch
        );

        await Assert.That(HouseholdRules.FindNameProblem(household.Name)).IsNull();
        await Assert.That(household.Name).EndsWith("'s household");
        await Assert.That(household.Name.Length).IsEqualTo(Math.Min(length, 88) + 12);
    }

    [Test]
    public async Task A_new_household_name_does_not_cut_a_character_in_two()
    {
        var owner = new Account(
            Guid.NewGuid(),
            "sam@example.com",
            new string('a', 87) + "\U0001F600\U0001F600"
        );

        var household = Household.CreateStartingHousehold(
            owner,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch
        );

        await Assert.That(household.Name).IsEqualTo(new string('a', 87) + "'s household");
    }
}
