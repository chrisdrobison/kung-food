using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using KungFood.Testing;

namespace KungFood.Specs.AccessTokens;

public class MakingAndRevokingAccessTokens
{
    [Test]
    public async Task A_member_starts_with_no_tokens()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var listed = await system.Send<Result<IReadOnlyList<AccessToken>>>(
            new ListAccessTokens(sam.Caller)
        );

        await Assert.That(listed.IsSuccess).IsTrue();
        await Assert.That(listed.Value).IsEmpty();
    }

    [Test]
    public async Task A_new_token_has_a_prefix_and_at_least_256_random_url_safe_bits_that_differ_every_time_and_is_listed_unused_with_its_name_and_time()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var first = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(sam.Caller, "  Claude Code on my laptop ")
        );
        var second = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(sam.Caller, "Desktop")
        );

        var listed = (
            await system.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(sam.Caller))
        ).Value;
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(first.Value.Secret).StartsWith("kf_");
        await Assert.That(first.Value.Secret.Length - 3).IsGreaterThanOrEqualTo(43);
        await Assert.That((first.Value.Secret.Length - 3) * 6).IsGreaterThanOrEqualTo(256);
        await Assert
            .That(first.Value.Secret[3..].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            .IsTrue();
        await Assert.That(first.Value.Secret).IsNotEqualTo(second.Value.Secret);
        await Assert.That(listed.Count).IsEqualTo(2);
        await Assert
            .That(listed.Single(t => t.Id == first.Value.Token.Id))
            .IsEqualTo(
                new AccessToken(
                    first.Value.Token.Id,
                    sam.AccountId,
                    sam.Caller.HouseholdId,
                    "Claude Code on my laptop",
                    system.Fake<FakeClock>().GetUtcNow(),
                    null
                )
            );
    }

    [Test]
    public async Task Only_the_hash_of_the_secret_is_kept_and_a_list_never_holds_the_secret()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(sam.Caller, "Laptop")
        );

        var stored = system.Fake<InMemoryAccessTokenRepository>().StoredHashes.Single();
        var listed = (
            await system.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(sam.Caller))
        ).Value;
        await Assert.That(stored).IsEquivalentTo(AccessTokenRules.HashOf(made.Value.Secret)!);
        await Assert.That(stored.Length).IsEqualTo(32);
        await Assert.That(listed.Single().ToString()).DoesNotContain(made.Value.Secret);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(
        "a name that is far too long for anyone to want it in a list, over sixty characters"
    )]
    [Arguments("two\nlines")]
    public async Task A_token_needs_a_name_of_one_to_sixty_characters(string? name)
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(sam.Caller, name)
        );

        await Assert.That(made.HasError<AccessTokenNameInvalid>()).IsTrue();
        await Assert.That(system.Fake<InMemoryAccessTokenRepository>().StoredHashes).IsEmpty();
    }

    [Test]
    public async Task A_member_can_have_ten_tokens_in_a_household_and_the_eleventh_is_refused_until_one_is_revoked()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var made = new List<IssuedAccessToken>();
        for (var i = 0; i < 10; i++)
            made.Add(
                (
                    await system.Send<Result<IssuedAccessToken>>(
                        new MakeAccessToken(sam.Caller, $"Token {i}")
                    )
                ).Value
            );

        var eleventh = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(sam.Caller, "One too many")
        );
        var others = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(alex.Caller, "Alex's own")
        );
        await system.Send<Result>(new RevokeAccessToken(sam.Caller, made[0].Token.Id));
        var afterRevoking = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(sam.Caller, "Room again")
        );

        await Assert.That(eleventh.HasError<AccessTokenLimitReached>()).IsTrue();
        await Assert.That(others.IsSuccess).IsTrue();
        await Assert.That(afterRevoking.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_token_resolves_to_its_member_and_household_and_a_revoked_one_stops_at_once()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = (
            await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Laptop"))
        ).Value;

        var resolved = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );
        var revoked = await system.Send<Result>(new RevokeAccessToken(sam.Caller, made.Token.Id));
        var after = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );

        await Assert.That(resolved.IsSuccess).IsTrue();
        await Assert.That(resolved.Value.AccountId).IsEqualTo(sam.AccountId);
        await Assert.That(resolved.Value.HouseholdId).IsEqualTo(sam.Caller.HouseholdId);
        await Assert.That(revoked.IsSuccess).IsTrue();
        await Assert.That(after.HasError<InvalidAccessToken>()).IsTrue();
    }

    [Test]
    public async Task Revoking_a_token_that_is_not_yours_or_not_there_changes_nothing()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var mine = (
            await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Mine"))
        ).Value;

        var theirs = await system.Send<Result>(new RevokeAccessToken(alex.Caller, mine.Token.Id));
        var nothing = await system.Send<Result>(new RevokeAccessToken(sam.Caller, Guid.NewGuid()));
        var again = await system.Send<Result>(new RevokeAccessToken(sam.Caller, mine.Token.Id));
        var twice = await system.Send<Result>(new RevokeAccessToken(sam.Caller, mine.Token.Id));

        var alexList = (
            await system.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(alex.Caller))
        ).Value;
        await Assert.That(theirs.HasError<NoSuchAccessToken>()).IsTrue();
        await Assert.That(nothing.HasError<NoSuchAccessToken>()).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(twice.HasError<NoSuchAccessToken>()).IsTrue();
        await Assert.That(alexList).IsEmpty();
    }

    [Test]
    public async Task Another_members_list_never_shows_my_tokens()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Mine"));

        var theirs = await system.Send<Result<IReadOnlyList<AccessToken>>>(
            new ListAccessTokens(alex.Caller)
        );

        await Assert.That(theirs.Value).IsEmpty();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("kf_short")]
    [Arguments("kf_not*url*safe*not*url*safe*not*url*safe*abcd")]
    [Arguments("nope_0123456789012345678901234567890123456789012")]
    public async Task A_missing_or_malformed_or_unknown_secret_is_the_same_refusal(string? secret)
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Laptop"));

        var read = await system.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(secret));
        var guess = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(AccessTokenRules.NewSecret())
        );

        await Assert.That(read.HasError<InvalidAccessToken>()).IsTrue();
        await Assert.That(guess.HasError<InvalidAccessToken>()).IsTrue();
        await Assert
            .That(read.Errors.Select(e => e.Message))
            .IsEquivalentTo(guess.Errors.Select(e => e.Message));
    }

    [Test]
    public async Task A_token_of_a_member_who_has_left_the_household_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = (
            await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Laptop"))
        ).Value;
        system.Fake<InMemoryHouseholdRepository>().Leave(sam.Caller.HouseholdId, sam.AccountId);

        var resolved = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );

        await Assert.That(resolved.HasError<InvalidAccessToken>()).IsTrue();
    }

    [Test]
    public async Task Using_a_token_sets_when_it_was_last_used_but_at_most_once_a_minute()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var clock = system.Fake<FakeClock>();
        var made = (
            await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Laptop"))
        ).Value;

        clock.Advance(TimeSpan.FromMinutes(5));
        var firstUse = clock.GetUtcNow();
        await system.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        clock.Advance(TimeSpan.FromSeconds(30));
        await system.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        var soon = (await LastUsed(system, sam)).LastUsedAt;
        clock.Advance(TimeSpan.FromSeconds(31));
        var later = clock.GetUtcNow();
        await system.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));

        await Assert.That(soon).IsEqualTo(firstUse);
        await Assert.That((await LastUsed(system, sam)).LastUsedAt).IsEqualTo(later);
    }

    [Test]
    public async Task A_refused_secret_sets_no_last_used()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Laptop"));

        await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(AccessTokenRules.NewSecret())
        );

        await Assert.That((await LastUsed(system, sam)).LastUsedAt).IsNull();
    }

    private static async Task<AccessToken> LastUsed(SpecSystem system, SignedUpAccount who) =>
        (
            await system.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(who.Caller))
        ).Value.Single();
}
