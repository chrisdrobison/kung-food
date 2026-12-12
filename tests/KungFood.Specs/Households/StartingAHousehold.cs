using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Specs.Accounts;
using KungFood.Testing;

namespace KungFood.Specs.Households;

public class StartingAHousehold
{
    [Test]
    public async Task A_new_account_owns_a_household_named_for_it()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = Guid.NewGuid();

        await system.Send<Result>(Register(sam, "sam@example.com", "Sam Cook"));
        var listed = await system.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(sam));

        await Assert.That(listed.IsSuccess).IsTrue();
        var household = listed.Value.Single();
        await Assert.That(household.Name).IsEqualTo("Sam Cook's household");
        await Assert
            .That(household.Members)
            .IsEquivalentTo([new Member(sam, "Sam Cook", HouseholdRole.Owner)]);
    }

    [Test]
    public async Task Each_new_account_gets_a_household_of_its_own()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = Guid.NewGuid();
        var alex = Guid.NewGuid();

        await system.Send<Result>(Register(sam, "sam@example.com", "Sam"));
        await system.Send<Result>(Register(alex, "alex@example.com", "Alex"));
        var samHouseholds = await system.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(sam)
        );
        var alexHouseholds = await system.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(alex)
        );

        await Assert
            .That(samHouseholds.Value.Single().Id)
            .IsNotEqualTo(alexHouseholds.Value.Single().Id);
    }

    [Test]
    public async Task A_registration_refused_for_its_email_starts_no_household()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        await system.Send<Result>(Register(Guid.NewGuid(), "sam@example.com", "Sam"));

        var refused = await system.Send<Result>(
            Register(Guid.NewGuid(), "sam@example.com", "Other")
        );

        await Assert.That(refused.HasError<EmailTaken>()).IsTrue();
        await Assert.That(system.Fake<InMemoryHouseholdRepository>().All.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_registration_refused_for_its_details_starts_no_household()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();

        var refused = await system.Send<Result>(Register(Guid.NewGuid(), "sam@example.com", " "));

        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(system.Fake<InMemoryHouseholdRepository>().All).IsEmpty();
    }

    private static RegisterAccount Register(Guid id, string email, string displayName) =>
        new(id, email, displayName, SamplePasskey.With([1, 2, 3]));
}
