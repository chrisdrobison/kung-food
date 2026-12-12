using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using KungFood.Testing;

namespace KungFood.Specs.AccessTokens;

public class PermissionsOfAccessTokens
{
    [Test]
    public async Task A_token_made_without_a_permission_is_read_only_and_says_so_when_listed_and_resolved()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = (
            await system.Send<Result<IssuedAccessToken>>(new MakeAccessToken(sam.Caller, "Laptop"))
        ).Value;

        var listed = (
            await system.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(sam.Caller))
        ).Value;
        var owner = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );
        await Assert.That(made.Token.Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
        await Assert.That(listed.Single().Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
        await Assert.That(owner.Value.Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
    }

    [Test]
    public async Task A_token_made_to_change_the_shopping_list_keeps_that_permission()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = (
            await system.Send<Result<IssuedAccessToken>>(
                new MakeAccessToken(
                    sam.Caller,
                    "Shopper",
                    AccessTokenPermissions.ChangeShoppingList
                )
            )
        ).Value;

        var listed = (
            await system.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(sam.Caller))
        ).Value;
        var owner = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );
        await Assert
            .That(listed.Single().Permissions)
            .IsEqualTo(AccessTokenPermissions.ChangeShoppingList);
        await Assert
            .That(owner.Value.Permissions)
            .IsEqualTo(AccessTokenPermissions.ChangeShoppingList);
    }

    [Test]
    public async Task A_permission_nobody_defined_cannot_be_given()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(sam.Caller, "Odd", (AccessTokenPermissions)64)
        );

        await Assert.That(made.HasError<AccessTokenPermissionInvalid>()).IsTrue();
        await Assert.That(system.Fake<InMemoryAccessTokenRepository>().StoredHashes).IsEmpty();
    }

    [Test]
    public async Task Only_a_token_that_holds_a_permission_passes_a_check_for_it()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();

        var readOnly = await system.Send<Result>(
            new CheckAccessTokenPermission(
                AccessTokenPermissions.ReadOnly,
                AccessTokenPermissions.ChangeShoppingList
            )
        );
        var changing = await system.Send<Result>(
            new CheckAccessTokenPermission(
                AccessTokenPermissions.ChangeShoppingList,
                AccessTokenPermissions.ChangeShoppingList
            )
        );

        await Assert.That(readOnly.HasError<AccessTokenPermissionMissing>()).IsTrue();
        await Assert.That(changing.IsSuccess).IsTrue();
    }
}
