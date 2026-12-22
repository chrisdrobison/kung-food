using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.AccessTokens;

/// <summary>Making, listing, resolving and revoking access tokens.</summary>
public class MakingAndRevokingAccessTokens
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_member_starts_with_no_tokens()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var listed = await App.Send<Result<IReadOnlyList<AccessToken>>>(
            new ListAccessTokens(sam.Caller)
        );

        await Assert.That(listed.IsSuccess).IsTrue();
        await Assert.That(listed.Value).IsEmpty();
    }

    [Test]
    public async Task A_new_token_has_a_secret_of_its_own_and_is_listed_unused_with_its_name_and_time()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var first = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(sam.Caller, "  Claude Code on my laptop ")
        );
        var second = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(sam.Caller, "Desktop")
        );

        var listed = await ListAsync(sam);
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(first.Value.Secret).StartsWith(AccessTokenRules.Prefix);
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
                    App.Clock.GetUtcNow(),
                    null,
                    ExpiresAt: App.Clock.GetUtcNow().AddDays(90)
                )
            );
    }

    [Test]
    public async Task A_token_with_a_name_that_will_not_do_is_refused_and_makes_nothing()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var blank = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(sam.Caller, "   ")
        );
        var none = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(sam.Caller, null)
        );

        await Assert.That(blank.HasError<AccessTokenNameInvalid>()).IsTrue();
        await Assert.That(none.HasError<AccessTokenNameInvalid>()).IsTrue();
        await Assert.That(await ListAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_member_can_have_ten_tokens_in_a_household_and_the_eleventh_is_refused_until_one_is_revoked()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var made = new List<IssuedAccessToken>();
        for (var i = 0; i < 10; i++)
            made.Add(
                (
                    await App.Send<Result<IssuedAccessToken>>(
                        new CreateAccessToken(sam.Caller, $"Token {i}")
                    )
                ).Value
            );

        var eleventh = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(sam.Caller, "One too many")
        );
        var others = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(alex.Caller, "Alex's own")
        );
        await App.Send<Result>(new RevokeAccessToken(sam.Caller, made[0].Token.Id));
        var afterRevoking = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(sam.Caller, "Room again")
        );

        await Assert.That(eleventh.HasError<AccessTokenLimitReached>()).IsTrue();
        await Assert.That(others.IsSuccess).IsTrue();
        await Assert.That(afterRevoking.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_token_resolves_to_its_member_and_household_and_a_revoked_one_stops_at_once()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Laptop");

        var resolved = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );
        var revoked = await App.Send<Result>(new RevokeAccessToken(sam.Caller, made.Token.Id));
        var after = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        var listed = await ListAsync(sam);

        await Assert.That(resolved.IsSuccess).IsTrue();
        await Assert.That(resolved.Value.AccountId).IsEqualTo(sam.AccountId);
        await Assert.That(resolved.Value.HouseholdId).IsEqualTo(sam.Caller.HouseholdId);
        await Assert.That(revoked.IsSuccess).IsTrue();
        await Assert.That(after.HasError<AccessTokenInvalid>()).IsTrue();
        await Assert.That(listed).IsEmpty();
    }

    [Test]
    public async Task Revoking_a_token_that_is_not_yours_or_not_there_changes_nothing()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var mine = await MakeAsync(sam, "Mine");

        var theirs = await App.Send<Result>(new RevokeAccessToken(alex.Caller, mine.Token.Id));
        var nothing = await App.Send<Result>(new RevokeAccessToken(sam.Caller, Guid.NewGuid()));
        var again = await App.Send<Result>(new RevokeAccessToken(sam.Caller, mine.Token.Id));
        var twice = await App.Send<Result>(new RevokeAccessToken(sam.Caller, mine.Token.Id));

        await Assert.That(theirs.HasError<NoSuchAccessToken>()).IsTrue();
        await Assert.That(nothing.HasError<NoSuchAccessToken>()).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(twice.HasError<NoSuchAccessToken>()).IsTrue();
        await Assert.That(await ListAsync(alex)).IsEmpty();
    }

    [Test]
    public async Task Another_members_list_never_shows_my_tokens()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        await MakeAsync(sam, "Mine");

        await Assert.That(await ListAsync(alex)).IsEmpty();
    }

    [Test]
    [Arguments("kf_short")]
    public async Task A_malformed_or_unknown_secret_is_the_same_refusal(string? secret)
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        await MakeAsync(sam, "Laptop");

        var read = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(secret));
        var guess = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(AccessTokenRules.GenerateSecret())
        );

        await Assert.That(read.HasError<AccessTokenInvalid>()).IsTrue();
        await Assert.That(guess.HasError<AccessTokenInvalid>()).IsTrue();
        await Assert
            .That(read.Errors.Select(e => e.Message))
            .IsEquivalentTo(guess.Errors.Select(e => e.Message));
    }

    [Test]
    public async Task A_token_of_a_member_who_has_left_the_household_is_refused()
    {
        var owner = await RegisteredAccount.RegisterAsync(App, "Owner");
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var asMember = await sam.JoinAsync(App, owner);
        var made = (
            await App.Send<Result<IssuedAccessToken>>(new CreateAccessToken(asMember, "Laptop"))
        ).Value;
        // No command removes a member yet (leaving a household is not built), so the row is deleted as an admin.
        await using (var admin = await Databases.Open(App.System, Databases.AdminResource))
            await Databases.Run(
                admin,
                "DELETE FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @household AND \"AccountId\" = @account",
                ("household", asMember.HouseholdId),
                ("account", sam.AccountId)
            );

        var resolved = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );

        await Assert.That(resolved.HasError<AccessTokenInvalid>()).IsTrue();
    }

    [Test]
    public async Task Using_a_token_sets_when_it_was_last_used_but_at_most_once_a_minute()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Laptop");

        App.Clock.Advance(TimeSpan.FromMinutes(5));
        var firstUse = App.Clock.GetUtcNow();
        await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        App.Clock.Advance(TimeSpan.FromSeconds(30));
        await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        var soon = (await GetOnlyTokenAsync(sam)).LastUsedAt;
        App.Clock.Advance(TimeSpan.FromSeconds(31));
        var later = App.Clock.GetUtcNow();
        await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));

        await Assert.That(soon).IsEqualTo(firstUse);
        await Assert.That((await GetOnlyTokenAsync(sam)).LastUsedAt).IsEqualTo(later);
    }

    [Test]
    public async Task A_refused_secret_sets_no_last_used()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        await MakeAsync(sam, "Laptop");

        await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(AccessTokenRules.GenerateSecret())
        );

        await Assert.That((await GetOnlyTokenAsync(sam)).LastUsedAt).IsNull();
    }

    private async Task<IssuedAccessToken> MakeAsync(RegisteredAccount who, string name) =>
        (await App.Send<Result<IssuedAccessToken>>(new CreateAccessToken(who.Caller, name))).Value;

    private async Task<IReadOnlyList<AccessToken>> ListAsync(RegisteredAccount who) =>
        (
            await App.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(who.Caller))
        ).Value;

    private async Task<AccessToken> GetOnlyTokenAsync(RegisteredAccount who) =>
        (await ListAsync(who)).Single();
}
