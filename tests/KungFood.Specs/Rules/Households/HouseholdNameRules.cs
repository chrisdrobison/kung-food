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

        await Assert.That(HouseholdRules.NameProblem("")).IsEqualTo(HouseholdNameProblem.Missing);
        await Assert.That(HouseholdRules.NameProblem(longest)).IsNull();
        await Assert
            .That(HouseholdRules.NameProblem(longest + "a"))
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

        var renamed = household.Renamed("  New  ");

        await Assert.That(renamed.Name).IsEqualTo("New");
        await Assert.That(renamed.Id).IsEqualTo(household.Id);
        await Assert.That(renamed.Members).IsEquivalentTo(household.Members);
    }
}
