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

    [Test]
    public async Task A_token_may_hold_both_permissions_or_only_the_one_for_the_meal_plan()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        const AccessTokenPermissions both =
            AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan;

        var planner = (
            await system.Send<Result<IssuedAccessToken>>(
                new MakeAccessToken(sam.Caller, "Planner", AccessTokenPermissions.ChangeWeekPlan)
            )
        ).Value;
        var everything = (
            await system.Send<Result<IssuedAccessToken>>(
                new MakeAccessToken(sam.Caller, "Everything", both)
            )
        ).Value;

        var resolvedPlanner = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(planner.Secret)
        );
        var resolvedBoth = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(everything.Secret)
        );
        await Assert.That((int)resolvedPlanner.Value.Permissions).IsEqualTo(2);
        await Assert.That((int)resolvedBoth.Value.Permissions).IsEqualTo(3);
    }

    [Test]
    public async Task A_check_passes_only_when_every_permission_it_needs_is_held()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();

        async Task<bool> Passes(AccessTokenPermissions held, AccessTokenPermissions needed) =>
            (await system.Send<Result>(new CheckAccessTokenPermission(held, needed))).IsSuccess;

        await Assert
            .That(
                await Passes(
                    AccessTokenPermissions.ChangeShoppingList,
                    AccessTokenPermissions.ChangeWeekPlan
                )
            )
            .IsFalse();
        await Assert
            .That(
                await Passes(
                    AccessTokenPermissions.ChangeWeekPlan,
                    AccessTokenPermissions.ChangeShoppingList
                )
            )
            .IsFalse();
        await Assert
            .That(
                await Passes(
                    AccessTokenPermissions.ChangeShoppingList
                        | AccessTokenPermissions.ChangeWeekPlan,
                    AccessTokenPermissions.ChangeWeekPlan
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task A_value_with_a_defined_permission_and_an_undefined_one_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await system.Send<Result<IssuedAccessToken>>(
            new MakeAccessToken(
                sam.Caller,
                "Odd",
                AccessTokenPermissions.ChangeWeekPlan | (AccessTokenPermissions)8
            )
        );

        await Assert.That(made.HasError<AccessTokenPermissionInvalid>()).IsTrue();
    }

    [Test]
    public async Task A_token_made_to_change_recipes_keeps_that_alone_or_with_the_others()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var writer = (
            await system.Send<Result<IssuedAccessToken>>(
                new MakeAccessToken(sam.Caller, "Writer", AccessTokenPermissions.ChangeRecipes)
            )
        ).Value;
        var everything = (
            await system.Send<Result<IssuedAccessToken>>(
                new MakeAccessToken(sam.Caller, "Everything", AccessTokenRules.AllPermissions)
            )
        ).Value;

        var resolvedWriter = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(writer.Secret)
        );
        var resolvedAll = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(everything.Secret)
        );
        await Assert.That((int)resolvedWriter.Value.Permissions).IsEqualTo(4);
        await Assert.That((int)resolvedAll.Value.Permissions).IsEqualTo(7);
    }

    [Test]
    public async Task A_resolved_token_gives_its_name_so_what_it_saves_can_say_where_it_came_from()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = (
            await system.Send<Result<IssuedAccessToken>>(
                new MakeAccessToken(sam.Caller, "Claude Code on my laptop")
            )
        ).Value;

        var owner = await system.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(made.Secret)
        );

        await Assert.That(owner.Value.Name).IsEqualTo("Claude Code on my laptop");
        await Assert.That(owner.Value.Id).IsEqualTo(made.Token.Id);
    }

    [Test]
    public async Task A_token_that_may_only_change_the_shopping_list_or_the_plan_fails_a_check_for_recipes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();

        async Task<bool> Passes(AccessTokenPermissions held) =>
            (
                await system.Send<Result>(
                    new CheckAccessTokenPermission(held, AccessTokenPermissions.ChangeRecipes)
                )
            ).IsSuccess;

        await Assert.That(await Passes(AccessTokenPermissions.ReadOnly)).IsFalse();
        await Assert.That(await Passes(AccessTokenPermissions.ChangeShoppingList)).IsFalse();
        await Assert.That(await Passes(AccessTokenPermissions.ChangeWeekPlan)).IsFalse();
        await Assert.That(await Passes(AccessTokenPermissions.ChangeRecipes)).IsTrue();
        await Assert.That(await Passes(AccessTokenRules.AllPermissions)).IsTrue();
    }
}
