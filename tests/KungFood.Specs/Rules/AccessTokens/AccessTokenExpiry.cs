using KungFood.Domain.AccessTokens;

namespace KungFood.Specs.Rules.AccessTokens;

public class AccessTokenExpiry
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Each_lifetime_ends_at_an_exact_instant_after_now_and_never_has_none()
    {
        await Assert
            .That(AccessTokenRules.ComputeExpiry(AccessTokenLifetime.Days30, Now))
            .IsEqualTo(new DateTimeOffset(2027, 1, 6, 9, 0, 0, TimeSpan.Zero));
        await Assert
            .That(AccessTokenRules.ComputeExpiry(AccessTokenLifetime.Days90, Now))
            .IsEqualTo(new DateTimeOffset(2027, 3, 7, 9, 0, 0, TimeSpan.Zero));
        await Assert
            .That(AccessTokenRules.ComputeExpiry(AccessTokenLifetime.Year, Now))
            .IsEqualTo(new DateTimeOffset(2027, 12, 7, 9, 0, 0, TimeSpan.Zero));
        await Assert.That(AccessTokenRules.ComputeExpiry(AccessTokenLifetime.Never, Now)).IsNull();
    }

    [Test]
    [Arguments(AccessTokenLifetime.Days30)]
    [Arguments(AccessTokenLifetime.Days90)]
    [Arguments(AccessTokenLifetime.Year)]
    [Arguments(AccessTokenLifetime.Never)]
    public async Task A_named_lifetime_is_defined(AccessTokenLifetime lifetime)
    {
        await Assert.That(AccessTokenRules.IsDefined(lifetime)).IsTrue();
    }

    [Test]
    [Arguments(-1)]
    [Arguments(4)]
    [Arguments(99)]
    public async Task A_number_that_is_no_lifetime_is_not_defined(int value)
    {
        await Assert.That(AccessTokenRules.IsDefined((AccessTokenLifetime)value)).IsFalse();
    }

    [Test]
    public async Task A_token_is_expired_from_the_instant_it_expires_and_not_a_moment_before()
    {
        var expiresAt = Now.AddDays(30);

        await Assert
            .That(AccessTokenRules.IsExpired(expiresAt, expiresAt - TimeSpan.FromTicks(1)))
            .IsFalse();
        await Assert.That(AccessTokenRules.IsExpired(expiresAt, expiresAt)).IsTrue();
        await Assert
            .That(AccessTokenRules.IsExpired(expiresAt, expiresAt + TimeSpan.FromTicks(1)))
            .IsTrue();
    }

    [Test]
    public async Task A_token_with_no_expiry_is_never_expired()
    {
        await Assert.That(AccessTokenRules.IsExpired(null, DateTimeOffset.MaxValue)).IsFalse();
    }
}
