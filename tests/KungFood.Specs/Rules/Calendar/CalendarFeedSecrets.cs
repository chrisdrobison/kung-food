using System.Text;
using KungFood.Domain.Calendar;

namespace KungFood.Specs.Rules.Calendar;

public class CalendarFeedSecrets
{
    [Test]
    public async Task A_new_secret_is_url_safe_at_least_256_bits_and_differs_every_time()
    {
        var secrets = Enumerable
            .Range(0, 200)
            .Select(_ => CalendarFeedRules.GenerateSecret())
            .ToList();

        await Assert.That(secrets.Distinct().Count()).IsEqualTo(200);
        await Assert.That(secrets.All(s => s.Length * 6 >= 256)).IsTrue();
        await Assert
            .That(secrets.All(s => s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            .IsTrue();
    }

    [Test]
    public async Task The_hash_of_a_secret_is_its_32_byte_SHA_256_and_not_the_secret()
    {
        var secret = CalendarFeedRules.GenerateSecret();

        var hash = CalendarFeedRules.HashSecret(secret)!;

        await Assert.That(hash.Length).IsEqualTo(32);
        await Assert.That(hash).IsEquivalentTo(CalendarFeedRules.HashSecret(secret)!);
        await Assert.That(hash).IsNotEquivalentTo(Encoding.ASCII.GetBytes(secret));
        await Assert
            .That(hash)
            .IsNotEquivalentTo(CalendarFeedRules.HashSecret(CalendarFeedRules.GenerateSecret())!);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("short")]
    [Arguments("not*url*safe*not*url*safe*not*url*safe*abcd")]
    public async Task Text_that_cannot_be_a_secret_we_issued_has_no_hash(string? text)
    {
        await Assert.That(CalendarFeedRules.HashSecret(text)).IsNull();
    }

    [Test]
    public async Task An_issued_feed_is_on_since_the_time_given_and_holds_a_fresh_secret()
    {
        var household = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

        var issued = CalendarFeedRules.Issue(household, now);

        await Assert.That(issued.Feed).IsEqualTo(new CalendarFeed(household, now));
        await Assert.That(CalendarFeedRules.HashSecret(issued.Secret)).IsNotNull();
    }
}
