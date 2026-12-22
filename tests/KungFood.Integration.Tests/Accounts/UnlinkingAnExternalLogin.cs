using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

/// <summary>Removing a way to sign in.</summary>
public class UnlinkingAnExternalLogin
{
    private const string Google = "google";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_account_with_a_passkey_can_remove_its_only_google_login_and_it_no_longer_signs_in()
    {
        var id = await App.RegisterAccountAsync(CreateEmail());
        var subject = CreateSubject();
        await Link(id, subject);

        var removed = await Unlink(id, subject);

        var signedIn = await App.Send<Result<Account>>(
            new SignInWithExternalLogin(Google, subject, CreateEmail(), false, "Sam")
        );
        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(await ListExternalLoginsAsync(id)).IsEmpty();
        await Assert.That(signedIn.HasError<ExternalLoginEmailUnverified>()).IsTrue();
    }

    [Test]
    public async Task With_two_google_logins_one_can_be_removed_and_the_other_stays()
    {
        var (id, first) = await SignInWithGoogleOnlyAsync();
        var second = CreateSubject();
        await Link(id, second);

        var removed = await Unlink(id, first);

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert
            .That((await ListExternalLoginsAsync(id)).Select(l => l.Subject))
            .IsEquivalentTo([second]);
    }

    [Test]
    public async Task The_only_way_to_sign_in_is_refused_and_stays()
    {
        var (id, subject) = await SignInWithGoogleOnlyAsync();

        var removed = await Unlink(id, subject);

        await Assert.That(removed.HasError<LastSignInMethod>()).IsTrue();
        await Assert.That((await ListExternalLoginsAsync(id)).Single().Subject).IsEqualTo(subject);
    }

    [Test]
    public async Task Someone_elses_login_is_refused_as_if_it_did_not_exist_and_stays_with_its_owner()
    {
        var mine = await App.RegisterAccountAsync(CreateEmail());
        await Link(mine, CreateSubject());
        var (theirs, theirSubject) = await SignInWithGoogleOnlyAsync();

        var removed = await Unlink(mine, theirSubject);
        var unknown = await Unlink(mine, CreateSubject());

        await Assert.That(removed.HasError<NoSuchExternalLogin>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchExternalLogin>()).IsTrue();
        await Assert
            .That((await ListExternalLoginsAsync(theirs)).Single().Subject)
            .IsEqualTo(theirSubject);
    }

    [Test]
    public async Task The_last_passkey_of_an_account_with_no_other_way_in_is_refused()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();
        await App.Send<Result>(Register(id, CreateEmail(), "Sam", credential));

        var removed = await App.Send<Result>(new RemovePasskey(id, credential));

        await Assert.That(removed.HasError<LastSignInMethod>()).IsTrue();
        await Assert.That((await ListPasskeysAsync(id)).Count).IsEqualTo(1);
    }

    [Test]
    [Repeat(10)]
    public async Task Two_removals_at_once_leave_the_account_one_way_in()
    {
        var (id, first) = await SignInWithGoogleOnlyAsync();
        var second = CreateSubject();
        await Link(id, second);

        var results = await Task.WhenAll(Unlink(id, first), Unlink(id, second));

        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert.That(results.Count(r => r.HasError<LastSignInMethod>())).IsEqualTo(1);
        await Assert.That(await ListExternalLoginsAsync(id)).HasSingleItem();
    }

    [Test]
    [Repeat(10)]
    public async Task A_removal_beside_a_passkey_removal_leaves_the_account_one_way_in()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();
        await App.Send<Result>(Register(id, CreateEmail(), "Sam", credential));
        var subject = CreateSubject();
        await Link(id, subject);

        var results = await Task.WhenAll(
            Unlink(id, subject),
            App.Send<Result>(new RemovePasskey(id, credential))
        );

        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert.That(results.Count(r => r.HasError<LastSignInMethod>())).IsEqualTo(1);
        await Assert
            .That((await ListExternalLoginsAsync(id)).Count + (await ListPasskeysAsync(id)).Count)
            .IsEqualTo(1);
    }

    private async Task<(Guid Id, string Subject)> SignInWithGoogleOnlyAsync()
    {
        var subject = CreateSubject();
        var signedIn = await App.Send<Result<Account>>(
            new SignInWithExternalLogin(Google, subject, CreateEmail(), true, "Sam")
        );
        return (signedIn.Value.Id, subject);
    }

    private Task Link(Guid id, string subject) =>
        App.Send<Result>(new LinkExternalLogin(id, Google, subject));

    private Task<Result> Unlink(Guid id, string subject) =>
        App.Send<Result>(new UnlinkExternalLogin(id, Google, subject));

    private async Task<IReadOnlyList<ExternalLogin>> ListExternalLoginsAsync(Guid id) =>
        (await App.Send<Result<IReadOnlyList<ExternalLogin>>>(new ListExternalLogins(id))).Value;

    private async Task<IReadOnlyList<Passkey>> ListPasskeysAsync(Guid id) =>
        (await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(id))).Value;
}
