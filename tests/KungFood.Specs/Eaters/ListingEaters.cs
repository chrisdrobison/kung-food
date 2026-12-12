using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Specs.Households;
using KungFood.Testing;

namespace KungFood.Specs.Eaters;

public class ListingEaters
{
    [Test]
    public async Task A_new_household_lists_its_owner_as_an_eater_with_no_flags()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam Cook");

        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        var owner = listed.Value.Single();
        await Assert.That(owner.Id).IsEqualTo(sam.AccountId);
        await Assert.That(owner.Name).IsEqualTo("Sam Cook");
        await Assert.That(owner.AccountId).IsEqualTo(sam.AccountId);
        await Assert.That(owner.DietaryFlags).IsEmpty();
    }

    [Test]
    public async Task An_eater_with_no_login_appears_in_the_household_without_an_account()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var added = await system.Send<Result<Eater>>(
            new AddEater(sam.Caller, "Robin", [DietaryFlag.NutFree])
        );
        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(added.Value.AccountId).IsNull();
        await Assert.That(listed.Value.Select(e => e.Name)).IsEquivalentTo(["Sam", "Robin"]);
        await Assert.That(listed.Value.Single(e => e.Name == "Robin").Id).IsEqualTo(added.Value.Id);
        await Assert
            .That(listed.Value.Single(e => e.Name == "Robin").DietaryFlags)
            .IsEquivalentTo([DietaryFlag.NutFree]);
    }

    [Test]
    public async Task A_member_who_joins_is_listed_as_an_eater()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");

        system
            .Fake<InMemoryHouseholdRepository>()
            .Join(sam.Caller.HouseholdId, new Member(alex.AccountId, "Alex", HouseholdRole.Member));
        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        var joined = listed.Value.Single(e => e.Id == alex.AccountId);
        await Assert.That(joined.Name).IsEqualTo("Alex");
        await Assert.That(joined.AccountId).IsEqualTo(alex.AccountId);
    }

    [Test]
    public async Task Members_come_first_then_the_other_eaters_by_name()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Wren", []));
        await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Ash", []));

        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert
            .That(string.Join(",", listed.Value.Select(e => e.Name)))
            .IsEqualTo("Sam,Ash,Wren");
    }

    [Test]
    public async Task An_eater_is_read_by_id()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (
            await system.Send<Result<Eater>>(
                new AddEater(sam.Caller, "Robin", [DietaryFlag.Vegetarian])
            )
        ).Value;

        var read = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));
        var member = await system.Send<Result<Eater>>(new GetEater(sam.Caller, sam.AccountId));
        var missing = await system.Send<Result<Eater>>(new GetEater(sam.Caller, Guid.NewGuid()));

        await Assert.That(read.Value.Name).IsEqualTo("Robin");
        await Assert.That(read.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.Vegetarian]);
        await Assert.That(member.Value.Name).IsEqualTo("Sam");
        await Assert.That(missing.HasError<NoSuchEater>()).IsTrue();
    }
}
