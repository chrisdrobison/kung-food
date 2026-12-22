using KungFood.Domain.Admin;

namespace KungFood.Specs.Rules.Admin;

public class SigningInAgain
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Test]
    [Arguments(0, 0)]
    [Arguments(4, 59)]
    [Arguments(5, 0)]
    public async Task A_sign_in_of_at_most_five_minutes_ago_is_recent(int minutes, int seconds)
    {
        var signedIn = Now - new TimeSpan(0, minutes, seconds);

        await Assert.That(SignInRecency.IsRecent(signedIn, Now)).IsTrue();
    }

    [Test]
    public async Task A_sign_in_of_five_minutes_and_a_second_ago_is_not_recent()
    {
        await Assert.That(SignInRecency.IsRecent(Now - new TimeSpan(0, 5, 1), Now)).IsFalse();
    }

    [Test]
    public async Task An_unknown_sign_in_time_is_not_recent()
    {
        await Assert.That(SignInRecency.IsRecent(null, Now)).IsFalse();
    }
}
