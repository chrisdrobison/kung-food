using FluentResults;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Households;

/// <summary>Which accounts may act in which household.</summary>
public class ResolvingWhoActsInAHousehold
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_account_lists_only_its_own_households()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");

        var samSees = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(sam.AccountId)
        );
        var alexSees = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(alex.AccountId)
        );

        await Assert.That(samSees.Value.Select(h => h.Id)).IsEquivalentTo([sam.Caller.HouseholdId]);
        await Assert
            .That(alexSees.Value.Select(h => h.Id))
            .IsEquivalentTo([alex.Caller.HouseholdId]);
    }

    [Test]
    public async Task A_member_acting_in_their_own_household_reads_it()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var caller = await App.Send<Result<Caller>>(
            new ResolveCaller(sam.AccountId, sam.Caller.HouseholdId)
        );
        var read = await App.Send<Result<Household>>(new GetHousehold(caller.Value));

        await Assert.That(caller.Value.AccountId).IsEqualTo(sam.AccountId);
        await Assert.That(caller.Value.HouseholdId).IsEqualTo(sam.Caller.HouseholdId);
        await Assert.That(read.Value.Id).IsEqualTo(sam.Caller.HouseholdId);
        await Assert
            .That(read.Value.Members.Select(m => m.AccountId))
            .IsEquivalentTo([sam.AccountId]);
    }

    [Test]
    public async Task An_account_cannot_act_in_a_household_it_is_not_a_member_of()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");

        var caller = await App.Send<Result<Caller>>(
            new ResolveCaller(sam.AccountId, alex.Caller.HouseholdId)
        );

        await Assert.That(caller.HasError<NoSuchHousehold>()).IsTrue();
    }

    [Test]
    public async Task A_household_that_does_not_exist_is_refused_the_same_way_as_one_the_account_is_not_in()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");

        var someoneElses = await App.Send<Result<Caller>>(
            new ResolveCaller(sam.AccountId, alex.Caller.HouseholdId)
        );
        var missing = await App.Send<Result<Caller>>(
            new ResolveCaller(sam.AccountId, Guid.NewGuid())
        );

        await Assert
            .That(missing.Errors.Single().GetType())
            .IsEqualTo(someoneElses.Errors.Single().GetType());
        await Assert
            .That(missing.Errors.Single().Message)
            .IsEqualTo(someoneElses.Errors.Single().Message);
    }

    [Test]
    public async Task An_account_that_does_not_exist_cannot_act_in_any_household()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var caller = await App.Send<Result<Caller>>(
            new ResolveCaller(Guid.NewGuid(), sam.Caller.HouseholdId)
        );

        await Assert.That(caller.HasError<NoSuchHousehold>()).IsTrue();
    }

    [Test]
    public async Task Nothing_is_resolved_without_an_account_or_a_household()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var noAccount = await App.Send<Result<Caller>>(
            new ResolveCaller(Guid.Empty, sam.Caller.HouseholdId)
        );
        var noHousehold = await App.Send<Result<Caller>>(
            new ResolveCaller(sam.AccountId, Guid.Empty)
        );

        await Assert.That(noAccount.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(noHousehold.HasError<NoSuchHousehold>()).IsTrue();
    }
}
