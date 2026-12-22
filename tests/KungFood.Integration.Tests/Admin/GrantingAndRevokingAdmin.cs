using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Granting and revoking instance admin.</summary>
[NotInParallel("instance-admins")]
public class GrantingAndRevokingAdmin
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_admin_who_signed_in_two_minutes_ago_makes_another_account_an_admin_and_it_is_recorded()
    {
        var (ana, anaEmail, ben, benEmail) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);

        var result = await App.Send<Result>(new GrantAdmin(ana, ben, Noon.AddMinutes(-2)));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(await IsAdminAsync(ben)).IsTrue();
        await Assert.That(await GetGrantedByAsync(ben)).IsEqualTo(ana);
        var entry = (await ListAdminActionsAsync(ana)).Single();
        await Assert.That(entry.Action).IsEqualTo(AdminActionKind.AdminGranted);
        await Assert.That(entry.TargetKind).IsEqualTo(AdminTargetKind.Account);
        await Assert.That(entry.AdminAccountId).IsEqualTo(ana);
        await Assert.That(entry.AdminEmail).IsEqualTo(anaEmail);
        await Assert.That(entry.TargetId).IsEqualTo(ben);
        await Assert.That(entry.TargetName).IsEqualTo(benEmail);
        await Assert.That(entry.Details).IsNull();
        await Assert.That(entry.At).IsEqualTo(Noon);
    }

    [Test]
    public async Task An_admin_who_signed_in_ten_minutes_ago_is_told_to_sign_in_again_and_nothing_changes()
    {
        var (ana, _, ben, _) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);

        var result = await App.Send<Result>(new GrantAdmin(ana, ben, Noon.AddMinutes(-10)));

        await Assert.That(result.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That(await IsAdminAsync(ben)).IsFalse();
        await Assert.That(await ListAdminActionsAsync(ana)).IsEmpty();
    }

    [Test]
    public async Task A_session_with_no_sign_in_time_is_told_to_sign_in_again_before_a_revoke_changes_anything()
    {
        var (ana, _, ben, _) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        await App.MakeAdminAsync(ben);

        var result = await App.Send<Result>(new RevokeAdmin(ana, ben, null));

        await Assert.That(result.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That(await IsAdminAsync(ben)).IsTrue();
        await Assert.That(await ListAdminActionsAsync(ana)).IsEmpty();
    }

    [Test]
    public async Task Granting_admin_to_an_admin_and_revoking_it_from_a_non_admin_succeed_and_record_nothing()
    {
        var (ana, _, ben, _) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);
        await App.MakeAdminAsync(ben);

        var granted = await App.Send<Result>(new GrantAdmin(ana, ben, Noon));
        await App.Send<Result>(new RevokeAdmin(ana, ben, Noon));
        var revoked = await App.Send<Result>(new RevokeAdmin(ana, ben, Noon));

        await Assert.That(granted.IsSuccess).IsTrue();
        await Assert.That(revoked.IsSuccess).IsTrue();
        await Assert.That(await IsAdminAsync(ben)).IsFalse();
        await Assert.That((await ListAdminActionsAsync(ana)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Revoking_another_admins_admin_removes_it_and_is_recorded()
    {
        var (ana, _, ben, benEmail) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);
        await App.MakeAdminAsync(ben);

        var result = await App.Send<Result>(new RevokeAdmin(ana, ben, Noon));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(await IsAdminAsync(ben)).IsFalse();
        var entry = (await ListAdminActionsAsync(ana)).Single();
        await Assert.That(entry.Action).IsEqualTo(AdminActionKind.AdminRevoked);
        await Assert.That(entry.TargetName).IsEqualTo(benEmail);
    }

    [Test]
    public async Task The_only_admin_cannot_revoke_their_own_admin()
    {
        var (ana, _, _, _) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);

        var result = await App.Send<Result>(new RevokeAdmin(ana, ana, Noon));

        await Assert.That(result.HasError<LastAdmin>()).IsTrue();
        await Assert.That(await IsAdminAsync(ana)).IsTrue();
        await Assert.That(await ListAdminActionsAsync(ana)).IsEmpty();
    }

    [Test]
    public async Task An_admin_may_revoke_their_own_admin_while_another_admin_remains()
    {
        var (ana, _, ben, _) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);
        await App.MakeAdminAsync(ben);

        var result = await App.Send<Result>(new RevokeAdmin(ana, ana, Noon));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(await IsAdminAsync(ana)).IsFalse();
        await Assert.That(await IsAdminAsync(ben)).IsTrue();
    }

    [Test]
    [Repeat(5)]
    public async Task Two_admins_revoking_each_other_at_the_same_moment_leave_exactly_one()
    {
        var (ana, _, ben, _) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);
        await App.MakeAdminAsync(ben);

        var results = await Task.WhenAll(
            App.Send<Result>(new RevokeAdmin(ana, ben, Noon)),
            App.Send<Result>(new RevokeAdmin(ben, ana, Noon))
        );

        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert.That(results.Count(r => r.HasError<LastAdmin>())).IsEqualTo(1);
        var admins = (await IsAdminAsync(ana) ? 1 : 0) + (await IsAdminAsync(ben) ? 1 : 0);
        await Assert.That(admins).IsEqualTo(1);
    }

    [Test]
    public async Task Granting_or_revoking_an_account_that_does_not_exist_is_refused()
    {
        var (ana, _, _, _) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);

        var granted = await App.Send<Result>(new GrantAdmin(ana, Guid.NewGuid(), Noon));
        var revoked = await App.Send<Result>(new RevokeAdmin(ana, Guid.NewGuid(), Noon));

        await Assert.That(granted.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(revoked.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(await ListAdminActionsAsync(ana)).IsEmpty();
    }

    [Test]
    public async Task An_entry_keeps_both_emails_after_the_account_it_names_is_gone()
    {
        var (ana, anaEmail, ben, benEmail) = await RegisterTwoAccountsAsync(anaIsAdmin: true);
        App.Clock.Set(Noon);
        await App.Send<Result>(new GrantAdmin(ana, ben, Noon));
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """
            DELETE FROM "Households" WHERE "Id" IN (
                SELECT "HouseholdId" FROM "HouseholdMembers" WHERE "AccountId" = ANY(@ids))
            """,
            ("ids", new[] { ana, ben })
        );
        await Databases.Run(
            admin,
            """DELETE FROM "Accounts" WHERE "Id" = ANY(@ids)""",
            ("ids", new[] { ana, ben })
        );

        var entry = (await ListAdminActionsAsync(ana)).Single();

        await Assert.That(entry.AdminEmail).IsEqualTo(anaEmail);
        await Assert.That(entry.TargetName).IsEqualTo(benEmail);
    }

    private async Task<(
        Guid Ana,
        string AnaEmail,
        Guid Ben,
        string BenEmail
    )> RegisterTwoAccountsAsync(bool anaIsAdmin)
    {
        await App.RemoveAllAdminsAsync();
        var anaEmail = AccountScenes.CreateEmail("ana");
        var benEmail = AccountScenes.CreateEmail("ben");
        var ana = await App.RegisterAccountAsync(anaEmail, "Ana");
        var ben = await App.RegisterAccountAsync(benEmail, "Ben");
        if (anaIsAdmin)
            await App.MakeAdminAsync(ana);
        return (ana, anaEmail, ben, benEmail);
    }

    private async Task<bool> IsAdminAsync(Guid accountId) =>
        (await App.Send<Result<bool>>(new IsInstanceAdmin(accountId))).Value;

    private async Task<Guid?> GetGrantedByAsync(Guid accountId)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        var by = await Databases.QueryScalarAsync<object>(
            admin,
            """SELECT "GrantedBy" FROM "InstanceAdmins" WHERE "AccountId" = @id""",
            ("id", accountId)
        );
        return by as Guid?;
    }

    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(Guid admin) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, null, 1)))
            .Value
            .Entries;
}
