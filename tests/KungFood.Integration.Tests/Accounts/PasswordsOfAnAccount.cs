using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

/// <summary>Setting, changing and locking the password of an account.</summary>
public class PasswordsOfAnAccount
{
    private const string Hash = "hash-one";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Registering_with_a_password_creates_the_account_its_household_and_the_password_together()
    {
        var id = Guid.NewGuid();
        var email = CreateEmail();

        var registered = await RegisterWithPassword(id, $" {email.ToUpperInvariant()} ", Hash);

        var households = await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(id));
        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByEmail(email));
        await Assert.That(registered.IsSuccess).IsTrue();
        await Assert.That(households.Value.Single().IsOwnedBy(id)).IsTrue();
        await Assert.That(found.Value).IsEqualTo(new PasswordToCheck(id, Hash));
        await Assert.That(await HasPasswordAsync(id)).IsTrue();
        await Assert.That((await ListPasskeysAsync(id)).Count).IsEqualTo(0);
        await Assert.That((await ListExternalLoginsAsync(id)).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Registering_with_an_email_already_in_use_is_refused_and_stores_nothing()
    {
        var email = CreateEmail();
        await App.RegisterAccountAsync(email);
        var second = Guid.NewGuid();

        var registered = await RegisterWithPassword(second, email.ToUpperInvariant(), Hash);

        var account = await App.Send<Result<Account>>(new GetAccount(second));
        var households = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(second)
        );
        await Assert.That(registered.HasError<EmailTaken>()).IsTrue();
        await Assert.That(account.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(households.Value).IsEmpty();
        await Assert.That(await HasPasswordAsync(second)).IsFalse();
    }

    [Test]
    public async Task Registering_with_a_blank_name_is_refused_and_stores_no_password()
    {
        var id = Guid.NewGuid();

        var registered = await App.Send<Result>(
            new RegisterAccountWithPassword(id, CreateEmail(), "  ", Hash)
        );

        await Assert.That(registered.HasError<DisplayNameMissing>()).IsTrue();
        await Assert.That(await HasPasswordAsync(id)).IsFalse();
    }

    [Test]
    public async Task An_unknown_email_and_an_account_with_no_password_both_have_no_password_to_check()
    {
        var email = CreateEmail();
        await App.RegisterAccountAsync(email);

        var noPassword = await App.Send<Result<PasswordToCheck>>(
            new FindPasswordHashByEmail(email)
        );
        var unknown = await App.Send<Result<PasswordToCheck>>(
            new FindPasswordHashByEmail(CreateEmail())
        );

        await Assert.That(noPassword.HasError<NoPassword>()).IsTrue();
        await Assert.That(unknown.HasError<NoPassword>()).IsTrue();
    }

    [Test]
    public async Task The_email_is_found_in_any_case()
    {
        var email = CreateEmail();
        var id = await RegisterAsync(email);

        var found = await App.Send<Result<PasswordToCheck>>(
            new FindPasswordHashByEmail($" {email.ToUpperInvariant()} ")
        );

        await Assert.That(found.Value.AccountId).IsEqualTo(id);
    }

    [Test]
    public async Task The_fifth_wrong_password_locks_and_a_right_one_is_refused_until_fifteen_minutes_later()
    {
        App.Clock.Set(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        var email = CreateEmail();
        var id = await RegisterAsync(email);

        var wrong = new List<Result>();
        for (var i = 0; i < 5; i++)
            wrong.Add(await RecordPasswordAttemptAsync(id, false));
        var rightWhileLocked = await RecordPasswordAttemptAsync(id, true);
        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByEmail(email));
        App.Clock.Advance(TimeSpan.FromMinutes(14));
        var stillLocked = await RecordPasswordAttemptAsync(id, true);
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        var unlocked = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByEmail(email));
        var right = await RecordPasswordAttemptAsync(id, true);

        await Assert.That(wrong.Take(4).All(r => r.IsSuccess)).IsTrue();
        await Assert.That(wrong[4].HasError<PasswordLocked>()).IsTrue();
        await Assert.That(rightWhileLocked.HasError<PasswordLocked>()).IsTrue();
        await Assert.That(found.HasError<PasswordLocked>()).IsTrue();
        await Assert.That(stillLocked.HasError<PasswordLocked>()).IsTrue();
        await Assert.That(unlocked.IsSuccess).IsTrue();
        await Assert.That(right.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Four_wrong_passwords_then_the_right_one_start_the_count_again()
    {
        var id = await RegisterAsync(CreateEmail());

        for (var i = 0; i < 4; i++)
            await RecordPasswordAttemptAsync(id, false);
        var right = await RecordPasswordAttemptAsync(id, true);
        var wrongAgain = new List<Result>();
        for (var i = 0; i < 4; i++)
            wrongAgain.Add(await RecordPasswordAttemptAsync(id, false));

        await Assert.That(right.IsSuccess).IsTrue();
        await Assert.That(wrongAgain.All(r => r.IsSuccess)).IsTrue();
    }

    [Test]
    public async Task After_a_lock_has_ended_the_count_starts_again()
    {
        App.Clock.Set(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var id = await RegisterAsync(CreateEmail());
        for (var i = 0; i < 5; i++)
            await RecordPasswordAttemptAsync(id, false);
        App.Clock.Advance(TimeSpan.FromMinutes(15));

        var wrong = new List<Result>();
        for (var i = 0; i < 5; i++)
            wrong.Add(await RecordPasswordAttemptAsync(id, false));

        await Assert.That(wrong.Take(4).All(r => r.IsSuccess)).IsTrue();
        await Assert.That(wrong[4].HasError<PasswordLocked>()).IsTrue();
    }

    [Test]
    [Repeat(5)]
    public async Task Wrong_passwords_at_the_same_moment_are_all_counted()
    {
        var id = await RegisterAsync(CreateEmail());

        var results = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => RecordPasswordAttemptAsync(id, false))
        );

        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(4);
        await Assert.That(results.Count(r => r.HasError<PasswordLocked>())).IsEqualTo(6);
    }

    [Test]
    public async Task A_passkey_account_with_no_password_sets_one_with_its_session_alone_and_it_signs_in()
    {
        var email = CreateEmail();
        var id = await App.RegisterAccountAsync(email);

        var before = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByAccount(id));
        var set = await App.Send<Result>(new SetPasswordHash(id, Hash));

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByEmail(email));
        await Assert.That(before.HasError<NoPassword>()).IsTrue();
        await Assert.That(set.IsSuccess).IsTrue();
        await Assert.That(found.Value).IsEqualTo(new PasswordToCheck(id, Hash));
        await Assert.That((await ListPasskeysAsync(id)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_google_account_sets_a_password_and_both_ways_in_stay()
    {
        var subject = CreateSubject();
        var email = CreateEmail();
        var signedIn = await App.Send<Result<Account>>(
            new SignInWithExternalLogin("google", subject, email, true, "Sam")
        );
        var id = signedIn.Value.Id;

        await App.Send<Result>(new SetPasswordHash(id, Hash));

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByEmail(email));
        await Assert.That(found.Value.AccountId).IsEqualTo(id);
        await Assert.That((await ListExternalLoginsAsync(id)).Single().Subject).IsEqualTo(subject);
    }

    [Test]
    public async Task Setting_a_password_for_an_account_that_does_not_exist_is_refused()
    {
        var set = await App.Send<Result>(new SetPasswordHash(Guid.NewGuid(), Hash));

        await Assert.That(set.HasError<NoSuchAccount>()).IsTrue();
    }

    [Test]
    public async Task Changing_a_password_replaces_the_hash_and_clears_the_count()
    {
        var email = CreateEmail();
        var id = await RegisterAsync(email);
        for (var i = 0; i < 3; i++)
            await RecordPasswordAttemptAsync(id, false);

        await App.Send<Result>(new SetPasswordHash(id, "hash-two"));

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByEmail(email));
        var wrong = new List<Result>();
        for (var i = 0; i < 4; i++)
            wrong.Add(await RecordPasswordAttemptAsync(id, false));
        await Assert.That(found.Value.Hash).IsEqualTo("hash-two");
        await Assert.That(wrong.All(r => r.IsSuccess)).IsTrue();
    }

    [Test]
    public async Task Removing_a_password_beside_a_google_login_leaves_no_password_to_sign_in_with()
    {
        var email = CreateEmail();
        var id = await RegisterAsync(email);
        await App.Send<Result>(new LinkExternalLogin(id, "google", CreateSubject()));

        var removed = await App.Send<Result>(new RemovePassword(id));

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordHashByEmail(email));
        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(found.HasError<NoPassword>()).IsTrue();
        await Assert.That(await HasPasswordAsync(id)).IsFalse();
    }

    [Test]
    public async Task A_password_that_is_the_only_way_in_is_refused_and_stays()
    {
        var id = Guid.NewGuid();
        await RegisterWithPassword(id, CreateEmail(), Hash);

        var removed = await App.Send<Result>(new RemovePassword(id));

        await Assert.That(removed.HasError<LastSignInMethod>()).IsTrue();
        await Assert.That(await HasPasswordAsync(id)).IsTrue();
    }

    [Test]
    public async Task Removing_a_password_the_account_does_not_have_is_refused()
    {
        var id = await App.RegisterAccountAsync(CreateEmail());

        var removed = await App.Send<Result>(new RemovePassword(id));

        await Assert.That(removed.HasError<NoPassword>()).IsTrue();
    }

    [Test]
    public async Task A_google_login_is_removable_when_a_password_is_the_way_left()
    {
        var subject = CreateSubject();
        var signedIn = await App.Send<Result<Account>>(
            new SignInWithExternalLogin("google", subject, CreateEmail(), true, "Sam")
        );
        var id = signedIn.Value.Id;
        await App.Send<Result>(new SetPasswordHash(id, Hash));

        var unlinked = await App.Send<Result>(new UnlinkExternalLogin(id, "google", subject));

        await Assert.That(unlinked.IsSuccess).IsTrue();
        await Assert.That(await HasPasswordAsync(id)).IsTrue();
    }

    [Test]
    public async Task A_passkey_is_removable_when_a_password_is_the_way_left()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();
        await App.Send<Result>(Register(id, CreateEmail(), "Sam", credential));
        await App.Send<Result>(new SetPasswordHash(id, Hash));

        var removed = await App.Send<Result>(new RemovePasskey(id, credential));

        await Assert.That(removed.IsSuccess).IsTrue();
    }

    [Test]
    [Repeat(10)]
    public async Task A_password_removal_beside_a_google_removal_leaves_the_account_one_way_in()
    {
        var subject = CreateSubject();
        var signedIn = await App.Send<Result<Account>>(
            new SignInWithExternalLogin("google", subject, CreateEmail(), true, "Sam")
        );
        var id = signedIn.Value.Id;
        await App.Send<Result>(new SetPasswordHash(id, Hash));

        var results = await Task.WhenAll(
            App.Send<Result>(new RemovePassword(id)),
            App.Send<Result>(new UnlinkExternalLogin(id, "google", subject))
        );

        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert.That(results.Count(r => r.HasError<LastSignInMethod>())).IsEqualTo(1);
    }

    private async Task<Guid> RegisterAsync(string email)
    {
        var id = Guid.NewGuid();
        await RegisterWithPassword(id, email, Hash);
        return id;
    }

    private Task<Result> RegisterWithPassword(Guid id, string email, string hash) =>
        App.Send<Result>(new RegisterAccountWithPassword(id, email, "Sam", hash));

    private Task<Result> RecordPasswordAttemptAsync(Guid id, bool correct) =>
        App.Send<Result>(new RecordPasswordAttempt(id, correct));

    private async Task<bool> HasPasswordAsync(Guid id) =>
        (await App.Send<Result<bool>>(new HasPassword(id))).Value;

    private async Task<IReadOnlyList<ExternalLogin>> ListExternalLoginsAsync(Guid id) =>
        (await App.Send<Result<IReadOnlyList<ExternalLogin>>>(new ListExternalLogins(id))).Value;

    private async Task<IReadOnlyList<Passkey>> ListPasskeysAsync(Guid id) =>
        (await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(id))).Value;
}
