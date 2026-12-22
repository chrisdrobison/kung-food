using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.AccessTokens;

/// <summary>When an access token expires, and what an expired one can still do.</summary>
public class ExpiryOfAccessTokens
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_token_made_without_a_lifetime_expires_in_ninety_days_and_is_listed_with_that_instant()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var made = await MakeAsync(sam, "Laptop");

        var expected = App.Clock.GetUtcNow().AddDays(90);
        await Assert.That(made.Token.ExpiresAt).IsEqualTo(expected);
        await Assert.That((await ListAsync(sam)).Single().ExpiresAt).IsEqualTo(expected);
    }

    [Test]
    public async Task A_token_made_to_never_expire_has_no_expiry_and_works_whenever_it_is_used()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Forever", AccessTokenLifetime.Never);

        App.Clock.Advance(TimeSpan.FromDays(3650));
        var resolved = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );

        await Assert.That(made.Token.ExpiresAt).IsNull();
        await Assert.That((await ListAsync(sam)).Single().ExpiresAt).IsNull();
        await Assert.That(resolved.IsSuccess).IsTrue();
        await Assert.That(resolved.Value.ExpiresAt).IsNull();
    }

    [Test]
    public async Task A_token_works_until_the_instant_it_expires_and_is_refused_from_then_as_a_revoked_one_is()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Month", AccessTokenLifetime.Days30);
        var revoked = await MakeAsync(sam, "Revoked", AccessTokenLifetime.Days30);
        await App.Send<Result>(new RevokeAccessToken(sam.Caller, revoked.Token.Id));
        var expiresAt = made.Token.ExpiresAt!.Value;

        App.Clock.Set(expiresAt - TimeSpan.FromSeconds(1));
        var before = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        App.Clock.Set(expiresAt);
        var at = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        var gone = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(revoked.Secret));

        await Assert.That(before.IsSuccess).IsTrue();
        await Assert.That(at.HasError<AccessTokenInvalid>()).IsTrue();
        await Assert
            .That(at.Errors.Select(e => e.Message))
            .IsEquivalentTo(gone.Errors.Select(e => e.Message));
    }

    [Test]
    public async Task An_expired_token_is_still_listed_with_its_expiry_and_can_be_removed()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Short", AccessTokenLifetime.Days30);

        App.Clock.Advance(TimeSpan.FromDays(31));
        var listed = await ListAsync(sam);
        var removed = await App.Send<Result>(new RevokeAccessToken(sam.Caller, made.Token.Id));

        await Assert.That(listed.Single().ExpiresAt).IsEqualTo(made.Token.ExpiresAt);
        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(await ListAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_refused_expired_token_sets_no_last_used()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Short", AccessTokenLifetime.Days30);

        App.Clock.Advance(TimeSpan.FromDays(31));
        await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));

        await Assert.That((await ListAsync(sam)).Single().LastUsedAt).IsNull();
    }

    [Test]
    public async Task A_lifetime_that_is_not_one_of_the_four_is_refused_and_makes_nothing()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var made = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(
                sam.Caller,
                "Odd",
                AccessTokenPermissions.ReadOnly,
                (AccessTokenLifetime)99
            )
        );

        await Assert.That(made.HasError<AccessTokenLifetimeInvalid>()).IsTrue();
        await Assert.That(await ListAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_token_made_before_expiry_existed_has_none_and_still_works()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Old");
        await using (var admin = await Databases.Open(App.System, Databases.AdminResource))
            await Databases.Run(
                admin,
                "UPDATE \"AccessTokens\" SET \"ExpiresAt\" = NULL WHERE \"Id\" = @id",
                ("id", made.Token.Id)
            );

        App.Clock.Advance(TimeSpan.FromDays(1000));
        var resolved = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );

        await Assert.That((await ListAsync(sam)).Single().ExpiresAt).IsNull();
        await Assert.That(resolved.IsSuccess).IsTrue();
    }

    private async Task<IssuedAccessToken> MakeAsync(
        RegisteredAccount who,
        string name,
        AccessTokenLifetime? lifetime = null
    ) =>
        (
            await App.Send<Result<IssuedAccessToken>>(
                lifetime is { } chosen
                    ? new CreateAccessToken(
                        who.Caller,
                        name,
                        AccessTokenPermissions.ReadOnly,
                        chosen
                    )
                    : new CreateAccessToken(who.Caller, name)
            )
        ).Value;

    private async Task<IReadOnlyList<AccessToken>> ListAsync(RegisteredAccount who) =>
        (
            await App.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(who.Caller))
        ).Value;
}
