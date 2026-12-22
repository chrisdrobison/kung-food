using System.Text;
using KungFood.Domain.AccessTokens;

namespace KungFood.Specs.Rules.AccessTokens;

public class AccessTokenSecrets
{
    [Test]
    public async Task A_new_secret_has_a_prefix_and_at_least_256_random_url_safe_bits_that_differ_every_time()
    {
        var secrets = Enumerable
            .Range(0, 200)
            .Select(_ => AccessTokenRules.GenerateSecret())
            .ToList();

        await Assert.That(secrets.Distinct().Count()).IsEqualTo(200);
        await Assert.That(secrets.All(s => s.StartsWith("kf_"))).IsTrue();
        await Assert.That(secrets.All(s => s.Length == 46)).IsTrue();
        await Assert
            .That(
                secrets.All(s => s[3..].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            )
            .IsTrue();
    }

    [Test]
    public async Task The_hash_of_a_secret_is_its_32_byte_SHA_256_and_not_the_secret()
    {
        var secret = AccessTokenRules.GenerateSecret();

        var hash = AccessTokenRules.HashSecret(secret)!;

        await Assert.That(hash.Length).IsEqualTo(32);
        await Assert.That(hash).IsEquivalentTo(AccessTokenRules.HashSecret(secret)!);
        await Assert.That(hash).IsNotEquivalentTo(Encoding.ASCII.GetBytes(secret));
        await Assert
            .That(hash)
            .IsNotEquivalentTo(AccessTokenRules.HashSecret(AccessTokenRules.GenerateSecret())!);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("kf_short")]
    [Arguments("kf_not*url*safe*not*url*safe*not*url*safe*abcd")]
    [Arguments("nope_0123456789012345678901234567890123456789012")]
    public async Task Text_that_cannot_be_a_secret_we_issued_has_no_hash(string? text)
    {
        await Assert.That(AccessTokenRules.HashSecret(text)).IsNull();
    }
}
