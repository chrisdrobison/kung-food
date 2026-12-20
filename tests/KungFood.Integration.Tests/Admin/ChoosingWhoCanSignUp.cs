using FluentResults;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Admin;

// The mode is one setting for the whole server, so these tests run alone and leave sign-ups open.
[NotInParallel]
public class ChoosingWhoCanSignUp
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [After(Test)]
    public Task OpenAgain() => App.SetAsync(SignUpMode.Open);

    [Test]
    public async Task Sign_ups_are_open_until_an_admin_makes_them_invite_only_and_open_again_when_one_opens_them()
    {
        await App.SetAsync(SignUpMode.Open);
        var opened = await ModeAsync();
        await App.SetAsync(SignUpMode.InviteOnly);
        var closed = await ModeAsync();
        await App.SetAsync(SignUpMode.Open);
        var reopened = await ModeAsync();

        await Assert.That(opened).IsEqualTo(SignUpMode.Open);
        await Assert.That(closed).IsEqualTo(SignUpMode.InviteOnly);
        await Assert.That(reopened).IsEqualTo(SignUpMode.Open);
    }

    [Test]
    public async Task A_change_is_recorded_with_the_admin_and_the_server_as_the_target_and_nothing_else_is()
    {
        var ana = await App.Registered(AccountScenes.NewEmail("ana"));
        var anaEmail = (
            await App.Send<Result<KungFood.Domain.Accounts.Account>>(
                new KungFood.Application.Accounts.GetAccount(ana)
            )
        )
            .Value
            .Email;
        await App.SetAsync(SignUpMode.Open);
        App.Clock.Set(Noon);
        await App.SetAsync(SignUpMode.InviteOnly, ana);
        App.Clock.Set(Noon.AddMinutes(1));
        await App.SetAsync(SignUpMode.Open, ana);

        var entries = await ActionsOfAsync(ana);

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
        await App.SetAsync(SignUpMode.Open);

        await App.SetAsync(SignUpMode.Open, ana);
        await App.SetAsync(SignUpMode.InviteOnly);
        await App.SetAsync(SignUpMode.InviteOnly, ana);

        await Assert.That(await ActionsOfAsync(ana)).IsEmpty();
        await Assert.That(await ModeAsync()).IsEqualTo(SignUpMode.InviteOnly);
    }

    [Test]
    [Repeat(5)]
    public async Task Two_admins_closing_sign_ups_at_the_same_moment_record_one_change()
    {
        var ana = Guid.NewGuid();
        var ben = Guid.NewGuid();
        await App.SetAsync(SignUpMode.Open);

        await Task.WhenAll(
            App.SetAsync(SignUpMode.InviteOnly, ana),
            App.SetAsync(SignUpMode.InviteOnly, ben)
        );

        var recorded = (await ActionsOfAsync(ana)).Count + (await ActionsOfAsync(ben)).Count;
        await Assert.That(recorded).IsEqualTo(1);
    }

    private async Task<SignUpMode> ModeAsync() =>
        (await App.Send<Result<SignUpMode>>(new GetSignUpMode())).Value;

    private async Task<IReadOnlyList<AdminActionEntry>> ActionsOfAsync(Guid admin) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, null, 1)))
            .Value
            .Entries;
}
