using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Integration.Tests.UseCases;
using KungFood.StandIns;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

// The real handlers over Postgres, and the mail they send over SMTP into the Mailpit the AppHost runs. The hash is opaque here;
// hashing and the length rule are the transport's. The handler hands the mail to the server before it answers, so a mail
// that is not in the inbox when the answer comes is a mail that was not sent; each such test first waits for one it must get.
public class ResettingAPassword
{
    private const string Page = "https://kitchen.test/reset-password";
    private const string First = "hash-first";
    private const string Next = "hash-next";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Asking_for_a_link_sends_one_mail_to_that_address_with_the_subject_text_and_a_link_to_the_reset_page()
    {
        var email = NewEmail("ana");
        await Registered(email);

        var asked = await Ask($" {email.ToUpperInvariant()} ");

        var mail = (await App.Inbox.WaitForMailTo(email)).Single();
        var link = mail.FirstLink();
        await Assert.That(asked.IsSuccess).IsTrue();
        await Assert.That(mail.To).IsEquivalentTo([email]);
        await Assert.That(mail.Subject).IsEqualTo("Reset your Kung Food password");
        await Assert.That(link).StartsWith($"{Page}#");
        await Assert.That(link.Length).IsEqualTo(Page.Length + 1 + 43);
        await Assert
            .That(mail.Text)
            .IsEqualTo(
                "Someone asked to set a new password for your Kung Food account.\n\n"
                    + "Open this link within 30 minutes to choose one:\n"
                    + $"{link}\n\n"
                    + "If it was not you, ignore this email. Your password has not changed.\n"
            );
    }

    [Test]
    public async Task An_address_no_account_uses_gets_the_same_answer_and_no_mail()
    {
        var known = NewEmail();
        await Registered(known);
        var knownAsked = await Ask(known);
        await App.Inbox.WaitForMailTo(known);

        var unknown = NewEmail();
        var unknownAsked = await Ask(unknown);
        var malformed = await Ask("not an email");

        await Assert.That(unknownAsked.IsSuccess).IsEqualTo(knownAsked.IsSuccess);
        await Assert.That(malformed.IsSuccess).IsTrue();
        await Assert.That(await App.Inbox.MailTo(unknown)).IsEmpty();
    }

    [Test]
    public async Task A_link_sets_the_new_password_and_a_second_use_of_it_is_refused_and_changes_nothing()
    {
        var email = NewEmail();
        var id = await Registered(email);
        var token = await AskAndRead(email);

        var first = await Reset(token, Next);
        var second = await Reset(token, "hash-other");

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(email));
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(second.HasError<PasswordResetNotUsable>()).IsTrue();
        await Assert.That(found.Value).IsEqualTo(new PasswordToCheck(id, Next));
    }

    [Test]
    public async Task A_link_works_at_29_minutes_and_not_at_30()
    {
        var start = new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);
        App.Clock.Set(start);
        var early = NewEmail();
        var late = NewEmail();
        var earlyId = await Registered(early);
        var lateId = await Registered(late);
        var earlyToken = await AskAndRead(early);
        var lateToken = await AskAndRead(late);

        App.Clock.Set(start.AddMinutes(29));
        var at29 = await Reset(earlyToken, Next);
        App.Clock.Set(start.AddMinutes(30));
        var at30 = await Reset(lateToken, Next);

        var changed = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(early));
        var unchanged = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(late));
        await Assert.That(at29.IsSuccess).IsTrue();
        await Assert.That(at30.HasError<PasswordResetNotUsable>()).IsTrue();
        await Assert.That(changed.Value).IsEqualTo(new PasswordToCheck(earlyId, Next));
        await Assert.That(unchanged.Value).IsEqualTo(new PasswordToCheck(lateId, First));
    }

    [Test]
    public async Task Asking_again_replaces_the_link_so_only_the_newest_works()
    {
        var email = NewEmail();
        await Registered(email);
        await AskAndRead(email);
        await Ask(email);
        var mails = await App.Inbox.WaitForMailTo(email, count: 2);
        var older = TokenIn(mails[0]);
        var newer = TokenIn(mails[1]);

        var withOlder = await Reset(older, Next);
        var withNewer = await Reset(newer, Next);

        await Assert.That(withOlder.HasError<PasswordResetNotUsable>()).IsTrue();
        await Assert.That(withNewer.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_fourth_request_in_an_hour_sends_nothing_and_an_hour_after_the_first_one_sends_again()
    {
        var start = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
        var email = NewEmail();
        await Registered(email);
        for (var minute = 0; minute < 3; minute++)
        {
            App.Clock.Set(start.AddMinutes(minute));
            await Ask(email);
        }
        await App.Inbox.WaitForMailTo(email, count: 3);

        App.Clock.Set(start.AddMinutes(3));
        var fourth = await Ask(email);
        var held = await App.Inbox.MailTo(email);
        App.Clock.Set(start.AddMinutes(59));
        await Ask(email);
        var stillHeld = await App.Inbox.MailTo(email);
        App.Clock.Set(start.AddMinutes(60));
        var afterAnHour = await Ask(email);

        await Assert.That(fourth.IsSuccess).IsTrue();
        await Assert.That(held.Count).IsEqualTo(3);
        await Assert.That(stillHeld.Count).IsEqualTo(3);
        await Assert.That(afterAnHour.IsSuccess).IsTrue();
        await Assert.That((await App.Inbox.WaitForMailTo(email, count: 4)).Count).IsEqualTo(4);
    }

    [Test]
    public async Task A_reset_clears_the_wrong_password_count_and_the_lock()
    {
        var email = NewEmail();
        var id = await Registered(email);
        for (var i = 0; i < 5; i++)
            await App.Send<Result>(new RecordPasswordAttempt(id, false));
        var locked = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(email));
        var token = await AskAndRead(email);

        var reset = await Reset(token, Next);

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(email));
        await Assert.That(locked.HasError<PasswordLocked>()).IsTrue();
        await Assert.That(reset.IsSuccess).IsTrue();
        await Assert.That(found.Value).IsEqualTo(new PasswordToCheck(id, Next));
    }

    [Test]
    public async Task An_account_with_only_a_passkey_gets_a_password_and_keeps_its_passkey()
    {
        var email = NewEmail();
        var id = await App.Registered(email);
        var before = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(email));
        var token = await AskAndRead(email);

        var reset = await Reset(token, Next);

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(email));
        var passkeys = await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(id));
        await Assert.That(before.HasError<NoPassword>()).IsTrue();
        await Assert.That(reset.IsSuccess).IsTrue();
        await Assert.That(found.Value).IsEqualTo(new PasswordToCheck(id, Next));
        await Assert.That(passkeys.Value.Count).IsEqualTo(1);
    }

    [Test]
    [Repeat(3)]
    public async Task Two_requests_at_the_same_moment_with_one_link_cannot_both_win()
    {
        var email = NewEmail();
        var id = await Registered(email);
        var token = await AskAndRead(email);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(i => Reset(token, $"hash-{i}"))
        );

        var found = await App.Send<Result<PasswordToCheck>>(new FindPasswordByEmail(email));
        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert.That(results.Count(r => r.HasError<PasswordResetNotUsable>())).IsEqualTo(7);
        await Assert.That(found.Value.AccountId).IsEqualTo(id);
        await Assert.That(found.Value.Hash).IsNotEqualTo(First);
    }

    [Test]
    [Arguments("")]
    [Arguments("short")]
    [Arguments("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ-")]
    [Arguments("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ")]
    public async Task A_token_nobody_was_given_is_refused_the_same_way(string token)
    {
        var refused = await Reset(token, Next);

        await Assert.That(refused.HasError<PasswordResetNotUsable>()).IsTrue();
    }

    [Test]
    public async Task A_mail_server_that_refuses_the_message_still_gets_the_same_answer()
    {
        var email = NewEmail();
        await Registered(email);
        App.Mail.RefuseMailTo(email);

        var asked = await Ask(email);

        await Assert.That(asked.IsSuccess).IsTrue();
        await Assert.That(await App.Inbox.MailTo(email)).IsEmpty();
    }

    private async Task<Guid> Registered(string email)
    {
        var id = Guid.NewGuid();
        await App.Send<Result>(new RegisterAccountWithPassword(id, email, "Ana", First));
        return id;
    }

    private Task<Result> Ask(string email) =>
        App.Send<Result>(new RequestPasswordReset(email, Page));

    private Task<Result> Reset(string token, string hash) =>
        App.Send<Result>(new ResetPassword(token, hash));

    private async Task<string> AskAndRead(string email)
    {
        await Ask(email);
        return TokenIn((await App.Inbox.WaitForMailTo(email)).Last());
    }

    private static string TokenIn(ReceivedMail mail) => mail.FirstLink()[(Page.Length + 1)..];
}
