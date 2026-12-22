using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Eaters;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Eaters;

/// <summary>Adding, changing and removing eaters.</summary>
public class ChangingEaters
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_eater_is_kept_with_a_trimmed_name_and_its_flags()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var added = await App.Send<Result<Eater>>(
            new AddEater(sam.Caller, "  Robin ", [DietaryFlag.NutFree])
        );

        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, added.Value.Id));
        await Assert.That(added.Value.Name).IsEqualTo("Robin");
        await Assert.That(string.Join(",", added.Value.DietaryFlags)).IsEqualTo("NutFree");
        await Assert.That(read.Value.Name).IsEqualTo("Robin");
        await Assert.That(string.Join(",", read.Value.DietaryFlags)).IsEqualTo("NutFree");
    }

    [Test]
    public async Task An_eater_needs_a_name_of_a_sensible_length()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var blank = await App.Send<Result<Eater>>(new AddEater(sam.Caller, "  ", []));
        var tooLong = await App.Send<Result<Eater>>(
            new AddEater(sam.Caller, new string('r', EaterRules.NameMaxLength + 1), [])
        );
        var longest = await App.Send<Result<Eater>>(
            new AddEater(sam.Caller, new string('r', EaterRules.NameMaxLength), [])
        );
        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(blank.HasError<EaterNameMissing>()).IsTrue();
        await Assert.That(tooLong.HasError<EaterNameTooLong>()).IsTrue();
        await Assert.That(longest.IsSuccess).IsTrue();
        await Assert.That(listed.Value.Count).IsEqualTo(2);
    }

    [Test]
    public async Task An_eater_with_no_login_is_renamed_and_given_new_flags()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobinAsync(sam);

        var updated = await App.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, robin.Id, "Robyn", [DietaryFlag.DairyFree])
        );
        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(read.Value.Name).IsEqualTo("Robyn");
        await Assert.That(read.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.DairyFree]);
    }

    [Test]
    public async Task An_update_with_a_bad_name_changes_nothing()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobinAsync(sam);

        var refused = await App.Send<Result<Eater>>(new UpdateEater(sam.Caller, robin.Id, " ", []));
        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(refused.HasError<EaterNameMissing>()).IsTrue();
        await Assert.That(read.Value.Name).IsEqualTo("Robin");
        await Assert.That(read.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.NutFree]);
    }

    [Test]
    public async Task A_member_keeps_dietary_flags_under_their_own_name()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var updated = await App.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, sam.AccountId, "Sam", [DietaryFlag.GlutenFree])
        );
        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(listed.Value.Count).IsEqualTo(1);
        await Assert
            .That(listed.Value.Single().DietaryFlags)
            .IsEquivalentTo([DietaryFlag.GlutenFree]);
    }

    [Test]
    public async Task A_member_cannot_be_renamed_as_an_eater_or_removed()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        await alex.JoinAsync(App, sam);

        var renamed = await App.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, alex.AccountId, "Alexandra", [])
        );
        var removedOther = await App.Send<Result>(new RemoveEater(sam.Caller, alex.AccountId));
        var removedSelf = await App.Send<Result>(new RemoveEater(sam.Caller, sam.AccountId));
        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(renamed.HasError<EaterIsAMember>()).IsTrue();
        await Assert.That(removedOther.HasError<EaterIsAMember>()).IsTrue();
        await Assert.That(removedSelf.HasError<EaterIsAMember>()).IsTrue();
        await Assert.That(listed.Value.Select(e => e.Name)).IsEquivalentTo(["Sam", "Alex"]);
    }

    [Test]
    public async Task A_removed_eater_is_gone_and_cannot_be_removed_again()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = (await App.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;

        var removed = await App.Send<Result>(new RemoveEater(sam.Caller, robin.Id));
        var again = await App.Send<Result>(new RemoveEater(sam.Caller, robin.Id));
        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(again.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(read.HasError<NoSuchEater>()).IsTrue();
    }

    private async Task<Eater> AddRobinAsync(RegisteredAccount sam) =>
        (
            await App.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", [DietaryFlag.NutFree]))
        ).Value;
}
