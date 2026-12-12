using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Specs.Households;
using KungFood.Testing;

namespace KungFood.Specs.Eaters;

public class ChangingEaters
{
    [Test]
    public async Task A_name_is_trimmed_and_flags_are_kept_once_in_order()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var added = await system.Send<Result<Eater>>(
            new AddEater(
                sam.Caller,
                "  Robin ",
                [DietaryFlag.Vegan, DietaryFlag.NutFree, DietaryFlag.Vegan]
            )
        );

        await Assert.That(added.Value.Name).IsEqualTo("Robin");
        await Assert.That(string.Join(",", added.Value.DietaryFlags)).IsEqualTo("Vegan,NutFree");
    }

    [Test]
    public async Task An_eater_needs_a_name_of_a_sensible_length()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var blank = await system.Send<Result<Eater>>(new AddEater(sam.Caller, "  ", []));
        var tooLong = await system.Send<Result<Eater>>(
            new AddEater(sam.Caller, new string('r', EaterRules.NameMaxLength + 1), [])
        );
        var longest = await system.Send<Result<Eater>>(
            new AddEater(sam.Caller, new string('r', EaterRules.NameMaxLength), [])
        );
        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(blank.HasError<EaterNameMissing>()).IsTrue();
        await Assert.That(tooLong.HasError<EaterNameTooLong>()).IsTrue();
        await Assert.That(longest.IsSuccess).IsTrue();
        await Assert.That(listed.Value.Count).IsEqualTo(2);
    }

    [Test]
    public async Task An_eater_with_no_login_is_renamed_and_given_new_flags()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (
            await system.Send<Result<Eater>>(
                new AddEater(sam.Caller, "Robin", [DietaryFlag.NutFree])
            )
        ).Value;

        var updated = await system.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, robin.Id, "Robyn", [DietaryFlag.DairyFree])
        );
        var read = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(read.Value.Name).IsEqualTo("Robyn");
        await Assert.That(read.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.DairyFree]);
    }

    [Test]
    public async Task An_update_with_a_bad_name_changes_nothing()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (
            await system.Send<Result<Eater>>(
                new AddEater(sam.Caller, "Robin", [DietaryFlag.NutFree])
            )
        ).Value;

        var refused = await system.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, robin.Id, " ", [])
        );
        var read = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(refused.HasError<EaterNameMissing>()).IsTrue();
        await Assert.That(read.Value.Name).IsEqualTo("Robin");
        await Assert.That(read.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.NutFree]);
    }

    [Test]
    public async Task A_member_keeps_dietary_flags_under_their_own_name()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var updated = await system.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, sam.AccountId, "Sam", [DietaryFlag.GlutenFree])
        );
        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(listed.Value.Count).IsEqualTo(1);
        await Assert
            .That(listed.Value.Single().DietaryFlags)
            .IsEquivalentTo([DietaryFlag.GlutenFree]);
    }

    [Test]
    public async Task A_member_cannot_be_renamed_as_an_eater_or_removed()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        system
            .Fake<InMemoryHouseholdRepository>()
            .Join(sam.Caller.HouseholdId, new Member(alex.AccountId, "Alex", HouseholdRole.Member));

        var renamed = await system.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, alex.AccountId, "Alexandra", [])
        );
        var removedOther = await system.Send<Result>(new RemoveEater(sam.Caller, alex.AccountId));
        var removedSelf = await system.Send<Result>(new RemoveEater(sam.Caller, sam.AccountId));
        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(renamed.HasError<EaterIsAMember>()).IsTrue();
        await Assert.That(removedOther.HasError<EaterIsAMember>()).IsTrue();
        await Assert.That(removedSelf.HasError<EaterIsAMember>()).IsTrue();
        await Assert.That(listed.Value.Select(e => e.Name)).IsEquivalentTo(["Sam", "Alex"]);
    }

    [Test]
    public async Task A_removed_eater_is_gone_and_cannot_be_removed_again()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;

        var removed = await system.Send<Result>(new RemoveEater(sam.Caller, robin.Id));
        var again = await system.Send<Result>(new RemoveEater(sam.Caller, robin.Id));
        var read = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(again.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(read.HasError<NoSuchEater>()).IsTrue();
    }
}
