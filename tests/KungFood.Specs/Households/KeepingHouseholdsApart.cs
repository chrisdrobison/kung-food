using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Specs.Accounts;

namespace KungFood.Specs.Households;

public class KeepingHouseholdsApart
{
    [Test]
    public async Task An_account_lists_only_its_own_households()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var (sam, samHousehold) = await Registered(system, "sam@example.com", "Sam");
        var (alex, alexHousehold) = await Registered(system, "alex@example.com", "Alex");

        var samSees = await system.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(sam));
        var alexSees = await system.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(alex)
        );

        await Assert.That(samSees.Value.Select(h => h.Id)).IsEquivalentTo([samHousehold]);
        await Assert.That(alexSees.Value.Select(h => h.Id)).IsEquivalentTo([alexHousehold]);
    }

    [Test]
    public async Task A_member_acting_in_their_own_household_reads_it()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var (sam, samHousehold) = await Registered(system, "sam@example.com", "Sam");

        var caller = await system.Send<Result<Caller>>(new ResolveCaller(sam, samHousehold));
        var read = await system.Send<Result<Household>>(new GetHousehold(caller.Value));

        await Assert.That(caller.Value.AccountId).IsEqualTo(sam);
        await Assert.That(caller.Value.HouseholdId).IsEqualTo(samHousehold);
        await Assert.That(read.Value.Id).IsEqualTo(samHousehold);
        await Assert.That(read.Value.Members.Select(m => m.AccountId)).IsEquivalentTo([sam]);
    }

    [Test]
    public async Task An_account_cannot_act_in_a_household_it_is_not_a_member_of()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var (sam, _) = await Registered(system, "sam@example.com", "Sam");
        var (_, alexHousehold) = await Registered(system, "alex@example.com", "Alex");

        var caller = await system.Send<Result<Caller>>(new ResolveCaller(sam, alexHousehold));

        await Assert.That(caller.HasError<NoSuchHousehold>()).IsTrue();
    }

    [Test]
    public async Task A_household_that_does_not_exist_is_refused_the_same_way_as_one_the_account_is_not_in()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var (sam, _) = await Registered(system, "sam@example.com", "Sam");
        var (_, alexHousehold) = await Registered(system, "alex@example.com", "Alex");

        var someoneElses = await system.Send<Result<Caller>>(new ResolveCaller(sam, alexHousehold));
        var missing = await system.Send<Result<Caller>>(new ResolveCaller(sam, Guid.NewGuid()));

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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var (_, samHousehold) = await Registered(system, "sam@example.com", "Sam");

        var caller = await system.Send<Result<Caller>>(
            new ResolveCaller(Guid.NewGuid(), samHousehold)
        );

        await Assert.That(caller.HasError<NoSuchHousehold>()).IsTrue();
    }

    [Test]
    public async Task Nothing_is_resolved_without_an_account_or_a_household()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var (sam, samHousehold) = await Registered(system, "sam@example.com", "Sam");

        var noAccount = await system.Send<Result<Caller>>(
            new ResolveCaller(Guid.Empty, samHousehold)
        );
        var noHousehold = await system.Send<Result<Caller>>(new ResolveCaller(sam, Guid.Empty));

        await Assert.That(noAccount.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(noHousehold.HasError<NoSuchHousehold>()).IsTrue();
    }

    [Test]
    public async Task A_caller_cannot_be_made_without_an_account_or_a_household()
    {
        await Assert
            .That(() => new Caller(Guid.Empty, Guid.NewGuid()))
            .Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(() => new Caller(Guid.NewGuid(), Guid.Empty))
            .Throws<ArgumentOutOfRangeException>();
    }

    private static async Task<(Guid Account, Guid Household)> Registered(
        SpecSystem system,
        string email,
        string displayName
    )
    {
        var account = Guid.NewGuid();
        await system.Send<Result>(
            new RegisterAccount(account, email, displayName, SamplePasskey.With([1, 2, 3]))
        );
        var listed = await system.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(account)
        );
        return (account, listed.Value.Single().Id);
    }
}
