using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.AccessTokens;

/// <summary>The permissions an access token is made with, lists and resolves to.</summary>
public class PermissionsOfAccessTokens
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_token_made_without_a_permission_is_read_only_and_says_so_when_listed_and_resolved()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var made = await MakeAsync(sam, "Laptop");

        var listed = await ListAsync(sam);
        var owner = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
        await Assert.That(made.Token.Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
        await Assert.That(listed.Single().Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
        await Assert.That(owner.Value.Permissions).IsEqualTo(AccessTokenPermissions.ReadOnly);
    }

    [Test]
    public async Task A_token_made_to_change_the_shopping_list_keeps_that_permission()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var made = await MakeAsync(sam, "Shopper", AccessTokenPermissions.ChangeShoppingList);

        var listed = await ListAsync(sam);
        var owner = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));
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
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var made = await App.Send<Result<IssuedAccessToken>>(
            new CreateAccessToken(sam.Caller, "Odd", (AccessTokenPermissions)64)
        );

        await Assert.That(made.HasError<AccessTokenPermissionInvalid>()).IsTrue();
        await Assert.That(await ListAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_token_may_hold_both_permissions_or_only_the_one_for_the_meal_plan()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        const AccessTokenPermissions both =
            AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan;

        var planner = await MakeAsync(sam, "Planner", AccessTokenPermissions.ChangeWeekPlan);
        var everything = await MakeAsync(sam, "Everything", both);

        var resolvedPlanner = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(planner.Secret)
        );
        var resolvedBoth = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(everything.Secret)
        );
        await Assert.That((int)resolvedPlanner.Value.Permissions).IsEqualTo(2);
        await Assert.That((int)resolvedBoth.Value.Permissions).IsEqualTo(3);
    }

    [Test]
    public async Task A_token_made_to_change_recipes_keeps_that_alone_or_with_the_others()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var writer = await MakeAsync(sam, "Writer", AccessTokenPermissions.ChangeRecipes);
        var everything = await MakeAsync(sam, "Everything", AccessTokenRules.AllPermissions);

        var resolvedWriter = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(writer.Secret)
        );
        var resolvedAll = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(everything.Secret)
        );
        await Assert.That((int)resolvedWriter.Value.Permissions).IsEqualTo(4);
        await Assert.That((int)resolvedAll.Value.Permissions).IsEqualTo(15);
    }

    [Test]
    public async Task A_token_made_to_change_the_cook_log_keeps_that_and_one_made_before_it_does_not_have_it()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var cook = await MakeAsync(sam, "Cook", AccessTokenPermissions.ChangeCookLog);
        var reader = await MakeAsync(sam, "Reader");

        var resolvedCook = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(cook.Secret)
        );
        var resolvedReader = await App.Send<Result<AccessTokenOwner>>(
            new ResolveAccessToken(reader.Secret)
        );
        await Assert.That((int)resolvedCook.Value.Permissions).IsEqualTo(8);
        await Assert.That((int)resolvedReader.Value.Permissions).IsEqualTo(0);
    }

    [Test]
    public async Task A_resolved_token_gives_its_name_so_what_it_saves_can_say_where_it_came_from()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = await MakeAsync(sam, "Claude Code on my laptop");

        var owner = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(made.Secret));

        await Assert.That(owner.Value.Name).IsEqualTo("Claude Code on my laptop");
        await Assert.That(owner.Value.Id).IsEqualTo(made.Token.Id);
    }

    private async Task<IssuedAccessToken> MakeAsync(
        RegisteredAccount who,
        string name,
        AccessTokenPermissions permissions = AccessTokenPermissions.ReadOnly
    ) =>
        (
            await App.Send<Result<IssuedAccessToken>>(
                new CreateAccessToken(who.Caller, name, permissions)
            )
        ).Value;

    private async Task<IReadOnlyList<AccessToken>> ListAsync(RegisteredAccount who) =>
        (
            await App.Send<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(who.Caller))
        ).Value;
}
