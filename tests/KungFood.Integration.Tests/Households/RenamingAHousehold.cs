using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Households;

/// <summary>Renaming a household.</summary>
public class RenamingAHousehold
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<string> GetHouseholdNameAsync(RegisteredAccount reader) =>
        (await App.Send<Result<Household>>(new GetHousehold(reader.Caller))).Value.Name;

    [Test]
    public async Task An_owner_renames_the_household_and_every_member_reads_the_new_name()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var alexAsMember = await alex.JoinAsync(App, sam);

        var renamed = await App.Send<Result<Household>>(
            new RenameHousehold(sam.Caller, "  The Coles  ")
        );

        var read = await App.Send<Result<Household>>(new GetHousehold(alexAsMember));
        var listed = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(alex.AccountId)
        );
        await Assert.That(renamed.Value.Name).IsEqualTo("The Coles");
        await Assert.That(read.Value.Name).IsEqualTo("The Coles");
        await Assert.That(read.Value.Members).Count().IsEqualTo(2);
        await Assert.That(listed.Value.Select(h => h.Name)).Contains("The Coles");
    }

    [Test]
    public async Task A_member_who_is_not_an_owner_is_refused_and_the_name_is_unchanged()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var asMember = await alex.JoinAsync(App, sam);

        var refused = await App.Send<Result<Household>>(new RenameHousehold(asMember, "Mine now"));

        await Assert.That(refused.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(await GetHouseholdNameAsync(sam)).IsEqualTo("Sam's household");
    }

    [Test]
    public async Task Another_household_renames_only_its_own()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");

        await App.Send<Result<Household>>(new RenameHousehold(alex.Caller, "Alex and co"));

        var asSam = await App.Send<Result<Caller>>(
            new ResolveCaller(alex.AccountId, sam.Caller.HouseholdId)
        );
        await Assert.That(asSam.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(await GetHouseholdNameAsync(sam)).IsEqualTo("Sam's household");
        await Assert.That(await GetHouseholdNameAsync(alex)).IsEqualTo("Alex and co");
    }

    [Test]
    public async Task A_name_that_is_empty_or_too_long_is_refused_and_changes_nothing()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var empty = await App.Send<Result<Household>>(new RenameHousehold(sam.Caller, "  "));
        var tooLong = await App.Send<Result<Household>>(
            new RenameHousehold(sam.Caller, new string('x', HouseholdRules.NameMaxLength + 1))
        );

        await Assert.That(empty.HasError<HouseholdNameMissing>()).IsTrue();
        await Assert.That(tooLong.HasError<HouseholdNameTooLong>()).IsTrue();
        await Assert.That(await GetHouseholdNameAsync(sam)).IsEqualTo("Sam's household");
    }
}
