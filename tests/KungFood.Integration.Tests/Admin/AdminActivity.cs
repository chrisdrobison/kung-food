using FluentResults;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Reading the admin activity log.</summary>
[NotInParallel("instance-admins")]
public class AdminActivity
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Entries_are_listed_newest_first_and_each_filter_narrows_them_and_both_together_narrow_to_both()
    {
        var ana = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"));
        var cy = await App.RegisterAccountAsync(AccountScenes.CreateEmail("cy"));
        var ben = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ben"));
        var dee = await App.RegisterAccountAsync(AccountScenes.CreateEmail("dee"));
        await App.MakeAdminAsync(ana);
        await App.MakeAdminAsync(cy);
        App.Clock.Set(Noon);
        await App.Send<Result>(new GrantAdmin(ana, ben, Noon));
        App.Clock.Set(Noon.AddMinutes(1));
        await App.Send<Result>(new GrantAdmin(cy, dee, Noon.AddMinutes(1)));
        App.Clock.Set(Noon.AddMinutes(2));
        await App.Send<Result>(new RevokeAdmin(ana, ben, Noon.AddMinutes(2)));

        var byAna = await ListAsync(admin: ana);
        var ofBen = await ListAsync(target: ben);
        var both = await ListAsync(admin: cy, target: dee);
        var mismatch = await ListAsync(admin: cy, target: ben);

        await Assert
            .That(byAna.Entries.Select(e => (e.Action, e.TargetId)))
            .IsEquivalentTo(
                [(AdminActionKind.AdminRevoked, ben), (AdminActionKind.AdminGranted, ben)],
                CollectionOrdering.Matching
            );
        await Assert.That(byAna.Total).IsEqualTo(2);
        await Assert.That(ofBen.Entries.Select(e => e.AdminAccountId)).IsEquivalentTo([ana, ana]);
        await Assert.That(both.Entries.Single().AdminAccountId).IsEqualTo(cy);
        await Assert.That(mismatch.Entries).IsEmpty();
        await Assert.That(mismatch.Total).IsEqualTo(0);
    }

    [Test]
    public async Task A_page_holds_50_entries_a_page_below_1_reads_as_1_and_a_page_past_the_end_is_empty_with_the_true_total()
    {
        var ana = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"));
        var ben = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ben"));
        await App.MakeAdminAsync(ana);
        for (var i = 0; i < 51; i++)
        {
            var at = Noon.AddSeconds(i);
            App.Clock.Set(at);
            await App.Send<Result>(
                i % 2 == 0 ? new GrantAdmin(ana, ben, at) : new RevokeAdmin(ana, ben, at)
            );
        }

        var first = await ListAsync(admin: ana);
        var second = await ListAsync(admin: ana, page: 2);
        var zero = await ListAsync(admin: ana, page: 0);
        var past = await ListAsync(admin: ana, page: 9);

        await Assert.That(first.Entries.Count).IsEqualTo(50);
        await Assert.That(first.Total).IsEqualTo(51);
        await Assert.That(first.PageSize).IsEqualTo(50);
        await Assert.That(second.Entries.Count).IsEqualTo(1);
        await Assert.That(second.Page).IsEqualTo(2);
        await Assert.That(second.Entries.Single().At).IsEqualTo(Noon);
        await Assert.That(zero.Page).IsEqualTo(1);
        await Assert
            .That(zero.Entries.Select(e => e.Id))
            .IsEquivalentTo(first.Entries.Select(e => e.Id), CollectionOrdering.Matching);
        await Assert.That(past.Entries).IsEmpty();
        await Assert.That(past.Total).IsEqualTo(51);
    }

    [Test]
    public async Task An_entry_names_the_admin_as_they_are_now_and_has_no_name_once_their_account_is_gone()
    {
        var email = AccountScenes.CreateEmail("ana");
        var ana = await App.RegisterAccountAsync(email, "Ana");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var household = ben.Caller.HouseholdId;
        App.Clock.Set(Noon);
        await App.Send<Result>(new SuspendHousehold(ana, household));

        var before = (await ListAsync(target: household)).Entries.Single();
        await App.Send<Result>(new DeleteAccount(ana, ana, email, Noon.AddMinutes(-1)));
        var after = (await ListAsync(target: household)).Entries.Single();

        await Assert.That(before.AdminName).IsEqualTo("Ana");
        await Assert.That(after.AdminName).IsNull();
        await Assert.That(after.AdminEmail).IsEqualTo(before.AdminEmail);
    }

    private async Task<AdminActionPage> ListAsync(
        Guid? admin = null,
        Guid? target = null,
        int page = 1
    ) => (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, target, page))).Value;
}
