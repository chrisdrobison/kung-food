using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.OAuth;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Disabling and enabling an account.</summary>
[NotInParallel("instance-admins")]
public class DisablingAnAccount
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_account_may_sign_in_until_an_admin_disables_it_and_again_once_it_is_enabled()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        App.Clock.Set(Noon);

        var before = await App.Send<Result>(new CheckSignIn(ben.AccountId));
        var disabled = await App.Send<Result>(new DisableAccount(ana, ben.AccountId));
        var during = await App.Send<Result>(new CheckSignIn(ben.AccountId));
        var enabled = await App.Send<Result>(new EnableAccount(ana, ben.AccountId));
        var after = await App.Send<Result>(new CheckSignIn(ben.AccountId));

        await Assert.That(before.IsSuccess).IsTrue();
        await Assert.That(disabled.IsSuccess).IsTrue();
        await Assert.That(during.HasError<AccountDisabled>()).IsTrue();
        await Assert.That(enabled.IsSuccess).IsTrue();
        await Assert.That(after.IsSuccess).IsTrue();
    }

    [Test]
    public async Task An_account_nobody_has_cannot_sign_in()
    {
        var result = await App.Send<Result>(new CheckSignIn(Guid.NewGuid()));

        await Assert.That(result.HasError<NoSuchAccount>()).IsTrue();
    }

    [Test]
    public async Task Disabling_and_enabling_are_recorded_with_the_admin_and_the_accounts_email_and_nothing_else_is()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        var benEmail = (await App.Send<Result<Account>>(new GetAccount(ben.AccountId))).Value.Email;
        App.Clock.Set(Noon);
        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));
        App.Clock.Set(Noon.AddMinutes(1));
        await App.Send<Result>(new EnableAccount(ana, ben.AccountId));

        var entries = await ListAdminActionsAsync(ana);

        await Assert
            .That(entries.Select(e => e.Action))
            .IsEquivalentTo([AdminActionKind.AccountEnabled, AdminActionKind.AccountDisabled]);
        await Assert.That(entries.All(e => e.TargetKind == AdminTargetKind.Account)).IsTrue();
        await Assert.That(entries.All(e => e.TargetId == ben.AccountId)).IsTrue();
        await Assert.That(entries.All(e => e.TargetName == benEmail)).IsTrue();
        await Assert.That(entries[1].At).IsEqualTo(Noon);
        await Assert.That(entries[0].At).IsEqualTo(Noon.AddMinutes(1));
    }

    [Test]
    public async Task Disabling_a_disabled_account_and_enabling_an_enabled_one_succeed_and_record_nothing()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        App.Clock.Set(Noon);

        var enabledAlready = await App.Send<Result>(new EnableAccount(ana, ben.AccountId));
        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));
        var disabledAlready = await App.Send<Result>(new DisableAccount(ana, ben.AccountId));

        await Assert.That(enabledAlready.IsSuccess).IsTrue();
        await Assert.That(disabledAlready.IsSuccess).IsTrue();
        await Assert.That((await ListAdminActionsAsync(ana)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_account_that_does_not_exist_is_refused_for_both_and_nothing_is_recorded()
    {
        var (ana, _) = await RegisterAdminAndMemberAsync();

        var disabled = await App.Send<Result>(new DisableAccount(ana, Guid.NewGuid()));
        var enabled = await App.Send<Result>(new EnableAccount(ana, Guid.NewGuid()));

        await Assert.That(disabled.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(enabled.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(await ListAdminActionsAsync(ana)).IsEmpty();
    }

    [Test]
    public async Task An_admin_cannot_disable_their_own_account_and_nothing_is_recorded()
    {
        var (ana, _) = await RegisterAdminAndMemberAsync();

        var result = await App.Send<Result>(new DisableAccount(ana, ana));

        await Assert.That(result.HasError<CannotDisableOwnAccount>()).IsTrue();
        await Assert.That((await App.Send<Result>(new CheckSignIn(ana))).IsSuccess).IsTrue();
        await Assert.That(await ListAdminActionsAsync(ana)).IsEmpty();
    }

    [Test]
    public async Task A_disabled_admin_cannot_disable_the_only_enabled_admin()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        await App.MakeAdminAsync(ben.AccountId);
        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));

        var result = await App.Send<Result>(new DisableAccount(ben.AccountId, ana));

        await Assert.That(result.HasError<LastAdmin>()).IsTrue();
        await Assert.That((await App.Send<Result>(new CheckSignIn(ana))).IsSuccess).IsTrue();
    }

    [Test]
    [Repeat(5)]
    public async Task Two_admins_disabling_each_other_at_the_same_moment_leave_exactly_one_enabled()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        await App.MakeAdminAsync(ben.AccountId);

        var results = await Task.WhenAll(
            App.Send<Result>(new DisableAccount(ana, ben.AccountId)),
            App.Send<Result>(new DisableAccount(ben.AccountId, ana))
        );

        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert.That(results.Count(r => r.HasError<LastAdmin>())).IsEqualTo(1);
        var anaEnabled = (await App.Send<Result>(new CheckSignIn(ana))).IsSuccess ? 1 : 0;
        var benEnabled = (await App.Send<Result>(new CheckSignIn(ben.AccountId))).IsSuccess ? 1 : 0;
        var enabled = anaEnabled + benEnabled;
        await Assert.That(enabled).IsEqualTo(1);
    }

    [Test]
    public async Task An_admin_cannot_revoke_their_own_admin_when_the_only_other_admin_is_disabled()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        await App.MakeAdminAsync(ben.AccountId);
        App.Clock.Set(Noon);
        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));

        var result = await App.Send<Result>(new RevokeAdmin(ana, ana, Noon));

        await Assert.That(result.HasError<LastAdmin>()).IsTrue();
        await Assert.That((await App.Send<Result<bool>>(new IsInstanceAdmin(ana))).Value).IsTrue();
    }

    [Test]
    public async Task An_admin_may_revoke_the_admin_of_a_disabled_admin_because_it_leaves_the_enabled_ones_as_they_were()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        await App.MakeAdminAsync(ben.AccountId);
        App.Clock.Set(Noon);
        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));

        var result = await App.Send<Result>(new RevokeAdmin(ana, ben.AccountId, Noon));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert
            .That((await App.Send<Result<bool>>(new IsInstanceAdmin(ben.AccountId))).Value)
            .IsFalse();
    }

    [Test]
    public async Task A_disabled_member_is_refused_in_their_household_and_the_other_members_carry_on_and_enabling_restores_it()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        var cy = await RegisteredAccount.RegisterAsync(App, "Cy");
        var cyJoined = await cy.JoinAsync(App, ben);

        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));
        var benDuring = await App.Send<Result<Caller>>(
            new ResolveCaller(ben.AccountId, ben.Caller.HouseholdId)
        );
        var cyDuring = await App.Send<Result<Caller>>(
            new ResolveCaller(cy.AccountId, cyJoined.HouseholdId)
        );
        await App.Send<Result>(new EnableAccount(ana, ben.AccountId));
        var benAfter = await App.Send<Result<Caller>>(
            new ResolveCaller(ben.AccountId, ben.Caller.HouseholdId)
        );

        await Assert.That(benDuring.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(cyDuring.IsSuccess).IsTrue();
        await Assert.That(benAfter.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_disabled_accounts_access_token_is_refused_and_works_again_when_it_is_enabled()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        var made = (
            await App.Send<Result<IssuedAccessToken>>(new CreateAccessToken(ben.Caller, "Laptop"))
        ).Value;

        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));
        var during = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        await App.Send<Result>(new EnableAccount(ana, ben.AccountId));
        var after = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));

        await Assert.That(during.HasError<AccessTokenInvalid>()).IsTrue();
        await Assert.That(after.IsSuccess).IsTrue();
        await Assert.That(after.Value.AccountId).IsEqualTo(ben.AccountId);
    }

    [Test]
    public async Task A_disabled_accounts_oauth_grant_is_refused_and_works_again_when_it_is_enabled()
    {
        var (ana, ben) = await RegisterAdminAndMemberAsync();
        var check = new CheckOAuthGrant(ben.AccountId, ben.Caller.HouseholdId);

        await App.Send<Result>(new DisableAccount(ana, ben.AccountId));
        var during = await App.Send<Result>(check);
        await App.Send<Result>(new EnableAccount(ana, ben.AccountId));
        var after = await App.Send<Result>(check);

        await Assert.That(during.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(after.IsSuccess).IsTrue();
    }

    private async Task<(Guid Ana, RegisteredAccount Ben)> RegisterAdminAndMemberAsync()
    {
        await App.RemoveAllAdminsAsync();
        var ana = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"), "Ana");
        await App.MakeAdminAsync(ana);
        return (ana, await RegisteredAccount.RegisterAsync(App, "Ben"));
    }

    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(Guid admin) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, null, 1)))
            .Value
            .Entries;
}
