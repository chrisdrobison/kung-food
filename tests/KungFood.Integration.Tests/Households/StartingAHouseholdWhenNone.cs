using FluentResults;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Households;

/// <summary>A member with no household gets an empty one (issue 461, scenario 7).</summary>
public class StartingAHouseholdWhenNone
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_account_with_no_household_gets_an_empty_one_it_owns()
    {
        var sam = await CreateAccountWithoutHouseholdAsync();

        var started = (await Start(sam)).Value;

        var household = started.Single();
        await Assert
            .That(household.Members.Select(m => (m.AccountId, m.Role)))
            .IsEquivalentTo([(sam, HouseholdRole.Owner)]);
        await Assert.That(household.IsSuspended).IsFalse();
        await Assert.That(await ListHouseholdsAsync(sam)).IsEquivalentTo(started);
    }

    [Test]
    public async Task An_account_that_belongs_to_a_household_gets_its_households_and_none_is_added()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var answered = (await Start(sam.AccountId)).Value;

        await Assert.That(answered.Select(h => h.Id)).IsEquivalentTo([sam.Caller.HouseholdId]);
        await Assert.That(await ListHouseholdsAsync(sam.AccountId)).IsEquivalentTo(answered);
    }

    [Test]
    [Repeat(3)]
    public async Task Two_asking_at_once_start_one()
    {
        var sam = await CreateAccountWithoutHouseholdAsync();

        var answers = await Task.WhenAll(Start(sam), Start(sam));

        await Assert.That(answers.All(a => a.IsSuccess)).IsTrue();
        await Assert.That(await ListHouseholdsAsync(sam)).HasSingleItem();
        await Assert.That(answers.Select(a => a.Value.Single().Id).Distinct()).HasSingleItem();
    }

    private Task<Result<IReadOnlyList<Household>>> Start(Guid account) =>
        App.Send<Result<IReadOnlyList<Household>>>(new StartHouseholdIfNone(account));

    private async Task<IReadOnlyList<Household>> ListHouseholdsAsync(Guid account) =>
        (await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(account))).Value;

    private async Task<Guid> CreateAccountWithoutHouseholdAsync()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """DELETE FROM "Households" WHERE "Id" = @id""",
            ("id", sam.Caller.HouseholdId)
        );
        return sam.AccountId;
    }
}
