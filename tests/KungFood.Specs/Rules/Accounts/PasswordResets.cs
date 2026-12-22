using System.Text;
using KungFood.Domain.Accounts;

namespace KungFood.Specs.Rules.Accounts;

public class PasswordResets
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task A_link_lasts_thirty_minutes_from_the_moment_it_is_made()
    {
        var id = Guid.NewGuid();
        var account = Guid.NewGuid();

        var issued = PasswordResetRules.Issue(id, account, Now);

        await Assert.That(PasswordResetRules.Lifetime).IsEqualTo(TimeSpan.FromMinutes(30));
        await Assert.That(issued.Reset.Id).IsEqualTo(id);
        await Assert.That(issued.Reset.AccountId).IsEqualTo(account);
        await Assert.That(issued.Reset.CreatedAt).IsEqualTo(Now);
        await Assert.That(issued.Reset.ExpiresAt).IsEqualTo(Now.AddMinutes(30));
    }

    [Test]
    public async Task An_account_may_ask_three_times_in_sixty_minutes()
    {
        await Assert.That(PasswordResetRules.MaxRequests).IsEqualTo(3);
        await Assert.That(PasswordResetRules.Window).IsEqualTo(TimeSpan.FromMinutes(60));
    }

    [Test]
    public async Task A_token_is_43_url_safe_characters_and_differs_every_time()
    {
        var tokens = Enumerable
            .Range(0, 200)
            .Select(_ => PasswordResetRules.Issue(Guid.NewGuid(), Guid.NewGuid(), Now).Token)
            .ToList();

        await Assert.That(tokens.Distinct().Count()).IsEqualTo(200);
        await Assert.That(tokens.All(t => t.Length == 43)).IsTrue();
        await Assert
            .That(tokens.All(t => t.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            .IsTrue();
    }

    [Test]
    public async Task The_hash_of_a_token_is_its_32_byte_SHA_256_and_not_the_token()
    {
        var token = PasswordResetRules.Issue(Guid.NewGuid(), Guid.NewGuid(), Now).Token;

        var hash = PasswordResetRules.HashToken(token)!;

        await Assert.That(hash.Length).IsEqualTo(32);
        await Assert.That(hash).IsEquivalentTo(PasswordResetRules.HashToken(token)!);
        await Assert.That(hash).IsNotEquivalentTo(Encoding.ASCII.GetBytes(token));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("short")]
    [Arguments("this token has spaces in it and is not url safe")]
    [Arguments("0123456789012345678901234567890123456789012!")]
    [Arguments("01234567890123456789012345678901234567890123")]
    public async Task Text_that_cannot_be_a_token_has_no_hash(string? text)
    {
        await Assert.That(PasswordResetRules.HashToken(text)).IsNull();
    }

    [Test]
    public async Task The_mail_carries_the_link_in_the_fragment_and_says_what_to_do_if_it_was_not_you()
    {
        var token = PasswordResetRules.Issue(Guid.NewGuid(), Guid.NewGuid(), Now).Token;
        var link = PasswordResetRules.BuildResetLink("https://kitchen.test/reset-password", token);

        var mail = PasswordResetRules.BuildResetMail("ana@example.com", link);

        await Assert.That(link).IsEqualTo($"https://kitchen.test/reset-password#{token}");
        await Assert.That(mail.To).IsEqualTo("ana@example.com");
        await Assert.That(mail.Subject).IsEqualTo("Reset your Kung Food password");
        await Assert
            .That(mail.Text)
            .IsEqualTo(
                "Someone asked to set a new password for your Kung Food account.\n\n"
                    + "Open this link within 30 minutes to choose one:\n"
                    + $"{link}\n\n"
                    + "If it was not you, ignore this email. Your password has not changed.\n"
            );
    }
}
