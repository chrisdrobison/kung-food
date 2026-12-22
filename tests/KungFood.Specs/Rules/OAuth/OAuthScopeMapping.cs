using KungFood.Domain.AccessTokens;
using KungFood.Domain.OAuth;

namespace KungFood.Specs.Rules.OAuth;

public class OAuthScopeMapping
{
    [Test]
    public async Task Each_write_scope_is_one_permission_of_an_access_token()
    {
        await Assert
            .That(OAuthScopes.ToPermissions(["shopping:write"]))
            .IsEqualTo(AccessTokenPermissions.ChangeShoppingList);
        await Assert
            .That(OAuthScopes.ToPermissions(["plan:write"]))
            .IsEqualTo(AccessTokenPermissions.ChangeWeekPlan);
        await Assert
            .That(OAuthScopes.ToPermissions(["recipes:write"]))
            .IsEqualTo(AccessTokenPermissions.ChangeRecipes);
        await Assert
            .That(OAuthScopes.ToPermissions(["cooklog:write"]))
            .IsEqualTo(AccessTokenPermissions.ChangeCookLog);
    }

    [Test]
    public async Task Reading_needs_no_scope_and_a_scope_of_no_one_names_no_permission()
    {
        await Assert.That(OAuthScopes.ToPermissions([])).IsEqualTo(AccessTokenPermissions.ReadOnly);
        await Assert
            .That(OAuthScopes.ToPermissions(["offline_access", "openid", "admin"]))
            .IsEqualTo(AccessTokenPermissions.ReadOnly);
    }

    [Test]
    public async Task Scopes_and_permissions_map_back_and_forth_in_a_fixed_order()
    {
        var all = OAuthScopes.ToPermissions([
            "cooklog:write",
            "shopping:write",
            "recipes:write",
            "plan:write",
        ]);

        await Assert.That(all).IsEqualTo(AccessTokenRules.AllPermissions);
        await Assert
            .That(OAuthScopes.ToScopes(all))
            .IsEquivalentTo(["shopping:write", "plan:write", "recipes:write", "cooklog:write"]);
        await Assert.That(OAuthScopes.ToScopes(AccessTokenPermissions.ReadOnly)).IsEmpty();
    }

    [Test]
    public async Task What_a_client_asks_for_is_the_scopes_of_ours_in_it_each_once()
    {
        await Assert
            .That(
                OAuthScopes.ParseRequestedScopes(
                    "plan:write  openid plan:write offline_access nonsense"
                )
            )
            .IsEquivalentTo(["plan:write", "offline_access"]);
        await Assert.That(OAuthScopes.ParseRequestedScopes(null)).IsEmpty();
    }

    [Test]
    public async Task A_grant_carries_the_scopes_the_member_chose_and_always_offline_access_so_a_connection_lasts()
    {
        await Assert
            .That(OAuthScopes.ListGrantedScopes(AccessTokenPermissions.ChangeRecipes))
            .IsEquivalentTo(["recipes:write", "offline_access"]);
        await Assert
            .That(OAuthScopes.ListGrantedScopes(AccessTokenPermissions.ReadOnly))
            .IsEquivalentTo(["offline_access"]);
    }
}
