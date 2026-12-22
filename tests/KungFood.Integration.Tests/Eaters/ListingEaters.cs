using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Eaters;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Eaters;

/// <summary>Listing the eaters of a household.</summary>
public class ListingEaters
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_new_household_lists_its_owner_as_an_eater_with_no_flags()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam Cook");

        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        var owner = listed.Value.Single();
        await Assert.That(owner.Id).IsEqualTo(sam.AccountId);
        await Assert.That(owner.Name).IsEqualTo("Sam Cook");
        await Assert.That(owner.AccountId).IsEqualTo(sam.AccountId);
        await Assert.That(owner.DietaryFlags).IsEmpty();
    }

    [Test]
    public async Task An_eater_with_no_login_appears_in_the_household_without_an_account()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var added = await App.Send<Result<Eater>>(
            new AddEater(sam.Caller, "Robin", [DietaryFlag.NutFree])
        );
        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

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
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");

        await alex.JoinAsync(App, sam);
        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        var joined = listed.Value.Single(e => e.Id == alex.AccountId);
        await Assert.That(joined.Name).IsEqualTo("Alex");
        await Assert.That(joined.AccountId).IsEqualTo(alex.AccountId);
    }

    [Test]
    public async Task A_member_is_listed_before_another_eater_whose_name_sorts_first()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        await App.Send<Result<Eater>>(new AddEater(sam.Caller, "Ash", []));

        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(string.Join(",", listed.Value.Select(e => e.Name))).IsEqualTo("Sam,Ash");
    }

    [Test]
    public async Task An_eater_is_read_by_id()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = (
            await App.Send<Result<Eater>>(
                new AddEater(sam.Caller, "Robin", [DietaryFlag.Vegetarian])
            )
        ).Value;

        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));
        var member = await App.Send<Result<Eater>>(new GetEater(sam.Caller, sam.AccountId));
        var missing = await App.Send<Result<Eater>>(new GetEater(sam.Caller, Guid.NewGuid()));

        await Assert.That(read.Value.Name).IsEqualTo("Robin");
        await Assert.That(read.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.Vegetarian]);
        await Assert.That(member.Value.Name).IsEqualTo("Sam");
        await Assert.That(missing.HasError<NoSuchEater>()).IsTrue();
    }
}
