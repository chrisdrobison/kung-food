using KungFood.Domain.Accounts;

namespace KungFood.Specs.Rules.Accounts;

public class AccountDetails
{
    [Test]
    public async Task An_email_is_trimmed_and_lower_cased_and_a_name_is_trimmed()
    {
        await Assert
            .That(AccountRules.CleanEmail(" Sam@Example.com "))
            .IsEqualTo("sam@example.com");
        await Assert.That(AccountRules.CleanEmail(null)).IsEqualTo("");
        await Assert.That(AccountRules.CleanDisplayName(" Sam Cook ")).IsEqualTo("Sam Cook");
    }

    [Test]
    public async Task An_address_with_one_at_sign_and_a_dotted_host_is_an_email()
    {
        await Assert.That(AccountRules.IsEmail("sam@example.com")).IsTrue();
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("not-an-email")]
    [Arguments("two@@example.com")]
    [Arguments("sam@")]
    [Arguments("Sam <sam@example.com>")]
    public async Task Anything_else_is_not_an_email_once_cleaned(string typed)
    {
        await Assert.That(AccountRules.IsEmail(AccountRules.CleanEmail(typed))).IsFalse();
    }

    [Test]
    public async Task A_person_with_no_name_from_the_provider_is_called_by_the_start_of_their_email()
    {
        await Assert
            .That(AccountRules.ChooseDisplayName(null, "sam.cook@example.com"))
            .IsEqualTo("sam.cook");
        await Assert
            .That(AccountRules.ChooseDisplayName(" Sam Cook ", "sam.cook@example.com"))
            .IsEqualTo("Sam Cook");
    }
}
