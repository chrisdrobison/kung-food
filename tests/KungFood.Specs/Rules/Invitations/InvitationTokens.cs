using System.Text;
using KungFood.Domain.Invitations;

namespace KungFood.Specs.Rules.Invitations;

public class InvitationTokens
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task An_invitation_lasts_seven_days_from_the_moment_it_is_made()
    {
        var household = Guid.NewGuid();
        var owner = Guid.NewGuid();
        var id = Guid.NewGuid();

        var issued = InvitationRules.Issue(id, household, owner, Now);

        await Assert.That(InvitationRules.Lifetime).IsEqualTo(TimeSpan.FromDays(7));
        await Assert.That(issued.Invitation.Id).IsEqualTo(id);
        await Assert.That(issued.Invitation.HouseholdId).IsEqualTo(household);
        await Assert.That(issued.Invitation.CreatedBy).IsEqualTo(owner);
        await Assert.That(issued.Invitation.CreatedAt).IsEqualTo(Now);
        await Assert.That(issued.Invitation.ExpiresAt).IsEqualTo(Now + TimeSpan.FromDays(7));
    }

    [Test]
    public async Task A_token_is_url_safe_carries_at_least_128_bits_and_differs_every_time()
    {
        var tokens = Enumerable
            .Range(0, 200)
            .Select(_ =>
                InvitationRules.Issue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now).Token
            )
            .ToList();

        await Assert.That(tokens.Distinct().Count()).IsEqualTo(200);
        await Assert.That(tokens.All(t => t.Length * 6 >= 128)).IsTrue();
        await Assert
            .That(tokens.All(t => t.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            .IsTrue();
    }

    [Test]
    public async Task The_hash_of_a_token_is_its_32_byte_SHA_256_and_not_the_token()
    {
        var token = InvitationRules
            .Issue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now)
            .Token;

        var hash = InvitationRules.HashToken(token)!;

        await Assert.That(hash.Length).IsEqualTo(32);
        await Assert.That(hash).IsEquivalentTo(InvitationRules.HashToken(token)!);
        await Assert.That(hash).IsNotEquivalentTo(Encoding.ASCII.GetBytes(token));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("short")]
    [Arguments("not*url*safe*not*url*safe*not*url*safe*abcd")]
    public async Task Text_that_cannot_be_a_token_we_issued_has_no_hash(string? text)
    {
        await Assert.That(InvitationRules.HashToken(text)).IsNull();
    }
}
