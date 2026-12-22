using KungFood.Domain.Accounts;

namespace KungFood.Specs.Rules.Accounts;

public class ConfirmingAnAccountsEmail
{
    [Test]
    [Arguments("ben@example.com")]
    [Arguments("  Ben@Example.COM ")]
    public async Task The_email_matches_ignoring_case_and_the_spaces_round_it(string typed)
    {
        await Assert.That(AccountRules.IsSameEmail(typed, "ben@example.com")).IsTrue();
    }

    [Test]
    [Arguments("")]
    [Arguments(null)]
    [Arguments("ben@example.org")]
    [Arguments("be n@example.com")]
    public async Task Any_other_text_does_not_match(string? typed)
    {
        await Assert.That(AccountRules.IsSameEmail(typed, "ben@example.com")).IsFalse();
    }
}
