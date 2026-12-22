using KungFood.Domain.Accounts;

namespace KungFood.Specs.Rules.Accounts;

public class PasswordLimits
{
    [Test]
    [Arguments(12)]
    [Arguments(60)]
    [Arguments(128)]
    public async Task A_password_of_12_to_128_characters_is_acceptable(int length)
    {
        await Assert.That(PasswordRules.IsAcceptable(new string('a', length))).IsTrue();
    }

    [Test]
    [Arguments(0)]
    [Arguments(11)]
    [Arguments(129)]
    public async Task A_shorter_or_longer_password_is_not_acceptable(int length)
    {
        await Assert.That(PasswordRules.IsAcceptable(new string('a', length))).IsFalse();
    }

    [Test]
    public async Task Characters_are_counted_as_typed_and_nothing_is_trimmed()
    {
        await Assert.That(PasswordRules.IsAcceptable("           a")).IsTrue();
        await Assert.That(PasswordRules.IsAcceptable("            ")).IsTrue();
        await Assert.That(PasswordRules.IsAcceptable("éééééééééé€é")).IsTrue();
    }

    [Test]
    public async Task The_fifth_wrong_password_in_a_row_locks_for_fifteen_minutes()
    {
        var now = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

        await Assert.That(PasswordRules.GetLockoutEnd(4, now)).IsNull();
        await Assert.That(PasswordRules.GetLockoutEnd(5, now)).IsEqualTo(now.AddMinutes(15));
        await Assert.That(PasswordRules.GetLockoutEnd(6, now)).IsEqualTo(now.AddMinutes(15));
    }

    [Test]
    public async Task A_lock_holds_until_its_end_and_not_after()
    {
        var end = new DateTimeOffset(2026, 12, 7, 9, 15, 0, TimeSpan.Zero);

        await Assert.That(PasswordRules.IsLocked(end, end.AddSeconds(-1))).IsTrue();
        await Assert.That(PasswordRules.IsLocked(end, end)).IsFalse();
        await Assert.That(PasswordRules.IsLocked(null, end)).IsFalse();
    }
}
