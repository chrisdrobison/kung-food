using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Eaters;

public class KeepingEatersApart
{
    [Test]
    public async Task Another_household_neither_lists_reads_changes_nor_removes_an_eater()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var robin = (
            await system.Send<Result<Eater>>(
                new AddEater(sam.Caller, "Robin", [DietaryFlag.NutFree])
            )
        ).Value;

        var alexSees = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(alex.Caller));
        var read = await system.Send<Result<Eater>>(new GetEater(alex.Caller, robin.Id));
        var updated = await system.Send<Result<Eater>>(
            new UpdateEater(alex.Caller, robin.Id, "Changed", [])
        );
        var removed = await system.Send<Result>(new RemoveEater(alex.Caller, robin.Id));
        var samStillSees = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(alexSees.Value.Select(e => e.Name)).IsEquivalentTo(["Alex"]);
        await Assert.That(read.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(updated.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(removed.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(samStillSees.Value.Name).IsEqualTo("Robin");
        await Assert.That(samStillSees.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.NutFree]);
    }

    [Test]
    public async Task An_eater_that_does_not_exist_is_refused_the_same_way_as_another_household_s()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;

        var someoneElses = await system.Send<Result<Eater>>(new GetEater(alex.Caller, robin.Id));
        var missing = await system.Send<Result<Eater>>(new GetEater(alex.Caller, Guid.NewGuid()));

        await Assert
            .That(missing.Errors.Single().GetType())
            .IsEqualTo(someoneElses.Errors.Single().GetType());
        await Assert
            .That(missing.Errors.Single().Message)
            .IsEqualTo(someoneElses.Errors.Single().Message);
    }

    [Test]
    public async Task A_member_s_flags_in_one_household_do_not_follow_them_to_another()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await system.Send<Result<Eater>>(
            new UpdateEater(alex.Caller, alex.AccountId, "Alex", [DietaryFlag.Vegan])
        );

        var samsList = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(samsList.Value.Single().DietaryFlags).IsEmpty();
    }
}
