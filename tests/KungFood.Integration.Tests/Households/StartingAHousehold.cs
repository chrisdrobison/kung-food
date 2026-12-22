using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Households;

public class StartingAHousehold
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_new_account_owns_a_household_named_for_it()
    {
        var sam = Guid.NewGuid();

        await App.Send<Result>(Register(sam, CreateEmail(), "Sam Cook"));
        var listed = await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(sam));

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
        var sam = await App.RegisterAccountAsync(CreateEmail());
        var alex = await App.RegisterAccountAsync(CreateEmail("alex"));

        var samHouseholds = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(sam)
        );
        var alexHouseholds = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(alex)
        );

        await Assert
            .That(samHouseholds.Value.Single().Id)
            .IsNotEqualTo(alexHouseholds.Value.Single().Id);
    }

    [Test]
    public async Task A_registration_refused_for_its_email_starts_no_household()
    {
        var email = CreateEmail();
        var first = await App.RegisterAccountAsync(email);
        var other = Guid.NewGuid();

        var refused = await App.Send<Result>(Register(other, email, "Other"));

        var firstHouseholds = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(first)
        );
        var otherHouseholds = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(other)
        );
        await Assert.That(refused.HasError<EmailTaken>()).IsTrue();
        await Assert.That(firstHouseholds.Value).HasSingleItem();
        await Assert.That(otherHouseholds.Value).IsEmpty();
    }

    [Test]
    public async Task A_registration_refused_for_its_details_starts_no_household()
    {
        var id = Guid.NewGuid();

        var refused = await App.Send<Result>(Register(id, CreateEmail(), " "));

        var households = await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(id));
        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(households.Value).IsEmpty();
    }
}
