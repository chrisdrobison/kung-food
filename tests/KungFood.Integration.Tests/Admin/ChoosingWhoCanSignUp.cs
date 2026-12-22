using FluentResults;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Reading and setting the sign-up mode.</summary>
[NotInParallel]
public class ChoosingWhoCanSignUp
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [After(Test)]
    public Task ReopenSignUpsAsync() => App.SetSignUpModeAsync(SignUpMode.Open);

    [Test]
    public async Task Sign_ups_are_open_until_an_admin_makes_them_invite_only_and_open_again_when_one_opens_them()
    {
        await App.SetSignUpModeAsync(SignUpMode.Open);
        var opened = await GetSignUpModeAsync();
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly);
        var closed = await GetSignUpModeAsync();
        await App.SetSignUpModeAsync(SignUpMode.Open);
        var reopened = await GetSignUpModeAsync();

        await Assert.That(opened).IsEqualTo(SignUpMode.Open);
        await Assert.That(closed).IsEqualTo(SignUpMode.InviteOnly);
        await Assert.That(reopened).IsEqualTo(SignUpMode.Open);
    }

    [Test]
    public async Task A_change_is_recorded_with_the_admin_and_the_server_as_the_target_and_nothing_else_is()
    {
        var ana = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"));
        var anaEmail = (
            await App.Send<Result<KungFood.Domain.Accounts.Account>>(
                new KungFood.Application.Accounts.GetAccount(ana)
            )
        )
            .Value
            .Email;
        await App.SetSignUpModeAsync(SignUpMode.Open);
        App.Clock.Set(Noon);
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly, ana);
        App.Clock.Set(Noon.AddMinutes(1));
        await App.SetSignUpModeAsync(SignUpMode.Open, ana);

        var entries = await ListAdminActionsAsync(ana);

        await Assert
            .That(entries.Select(e => e.Action))
            .IsEquivalentTo(
                [AdminActionKind.SignUpsOpened, AdminActionKind.SignUpsClosed],
                CollectionOrdering.Matching
            );
        await Assert.That(entries.All(e => e.TargetKind == AdminTargetKind.Server)).IsTrue();
        await Assert.That(entries.All(e => e.TargetId == Guid.Empty)).IsTrue();
        await Assert.That(entries.All(e => e.TargetName == "Sign-ups")).IsTrue();
        await Assert.That(entries.All(e => e.AdminEmail == anaEmail)).IsTrue();
        await Assert.That(entries[1].At).IsEqualTo(Noon);
        await Assert.That(entries[0].At).IsEqualTo(Noon.AddMinutes(1));
    }

    [Test]
    public async Task Saving_the_mode_the_server_already_has_succeeds_and_records_nothing()
    {
        var ana = Guid.NewGuid();
        await App.SetSignUpModeAsync(SignUpMode.Open);

        await App.SetSignUpModeAsync(SignUpMode.Open, ana);
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly);
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly, ana);

        await Assert.That(await ListAdminActionsAsync(ana)).IsEmpty();
        await Assert.That(await GetSignUpModeAsync()).IsEqualTo(SignUpMode.InviteOnly);
    }

    [Test]
    [Repeat(5)]
    public async Task Two_admins_closing_sign_ups_at_the_same_moment_record_one_change()
    {
        var ana = Guid.NewGuid();
        var ben = Guid.NewGuid();
        await App.SetSignUpModeAsync(SignUpMode.Open);

        await Task.WhenAll(
            App.SetSignUpModeAsync(SignUpMode.InviteOnly, ana),
            App.SetSignUpModeAsync(SignUpMode.InviteOnly, ben)
        );

        var recorded =
            (await ListAdminActionsAsync(ana)).Count + (await ListAdminActionsAsync(ben)).Count;
        await Assert.That(recorded).IsEqualTo(1);
    }

    private async Task<SignUpMode> GetSignUpModeAsync() =>
        (await App.Send<Result<SignUpMode>>(new GetSignUpMode())).Value;

    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(Guid admin) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, null, 1)))
            .Value
            .Entries;
}
