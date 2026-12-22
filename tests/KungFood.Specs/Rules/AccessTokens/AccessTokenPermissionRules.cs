using KungFood.Domain.AccessTokens;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.AccessTokens;

public class AccessTokenPermissionRules
{
    [Test]
    public async Task Each_permission_is_a_bit_of_its_own_and_all_of_them_are_the_defined_ones()
    {
        int[] values =
        [
            (int)AccessTokenPermissions.ReadOnly,
            (int)AccessTokenPermissions.ChangeShoppingList,
            (int)AccessTokenPermissions.ChangeWeekPlan,
            (int)AccessTokenPermissions.ChangeRecipes,
            (int)AccessTokenPermissions.ChangeCookLog,
            (int)AccessTokenRules.AllPermissions,
        ];

        await Assert.That(values).IsEquivalentTo([0, 1, 2, 4, 8, 15], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    [Arguments(8)]
    [Arguments(15)]
    public async Task A_value_made_only_of_defined_permissions_is_defined(int value)
    {
        await Assert.That(AccessTokenRules.IsDefined((AccessTokenPermissions)value)).IsTrue();
    }

    [Test]
    [Arguments(16)]
    [Arguments(64)]
    [Arguments(2 | 16)]
    public async Task A_value_with_a_permission_nobody_defined_is_not_defined(int value)
    {
        await Assert.That(AccessTokenRules.IsDefined((AccessTokenPermissions)value)).IsFalse();
    }

    [Test]
    public async Task A_token_holds_a_permission_only_when_it_has_been_given_it()
    {
        const AccessTokenPermissions shopping = AccessTokenPermissions.ChangeShoppingList;
        const AccessTokenPermissions plan = AccessTokenPermissions.ChangeWeekPlan;
        const AccessTokenPermissions recipes = AccessTokenPermissions.ChangeRecipes;

        await Assert
            .That(AccessTokenRules.HasPermissions(AccessTokenPermissions.ReadOnly, shopping))
            .IsFalse();
        await Assert.That(AccessTokenRules.HasPermissions(shopping, shopping)).IsTrue();
        await Assert.That(AccessTokenRules.HasPermissions(shopping, plan)).IsFalse();
        await Assert.That(AccessTokenRules.HasPermissions(plan, shopping)).IsFalse();
        await Assert.That(AccessTokenRules.HasPermissions(shopping | plan, plan)).IsTrue();
        await Assert
            .That(AccessTokenRules.HasPermissions(shopping | plan, shopping | plan))
            .IsTrue();
        await Assert
            .That(AccessTokenRules.HasPermissions(shopping | plan, shopping | recipes))
            .IsFalse();
    }

    [Test]
    public async Task Only_a_token_that_may_change_the_cook_log_passes_a_check_for_it()
    {
        const AccessTokenPermissions cookLog = AccessTokenPermissions.ChangeCookLog;

        await Assert
            .That(AccessTokenRules.HasPermissions(AccessTokenPermissions.ReadOnly, cookLog))
            .IsFalse();
        await Assert
            .That(AccessTokenRules.HasPermissions(AccessTokenPermissions.ChangeRecipes, cookLog))
            .IsFalse();
        await Assert.That(AccessTokenRules.HasPermissions(cookLog, cookLog)).IsTrue();
        await Assert
            .That(AccessTokenRules.HasPermissions(AccessTokenRules.AllPermissions, cookLog))
            .IsTrue();
    }

    [Test]
    public async Task Only_a_token_that_may_change_recipes_passes_a_check_for_recipes()
    {
        const AccessTokenPermissions recipes = AccessTokenPermissions.ChangeRecipes;

        await Assert
            .That(AccessTokenRules.HasPermissions(AccessTokenPermissions.ReadOnly, recipes))
            .IsFalse();
        await Assert
            .That(
                AccessTokenRules.HasPermissions(AccessTokenPermissions.ChangeShoppingList, recipes)
            )
            .IsFalse();
        await Assert
            .That(AccessTokenRules.HasPermissions(AccessTokenPermissions.ChangeWeekPlan, recipes))
            .IsFalse();
        await Assert.That(AccessTokenRules.HasPermissions(recipes, recipes)).IsTrue();
        await Assert
            .That(AccessTokenRules.HasPermissions(AccessTokenRules.AllPermissions, recipes))
            .IsTrue();
    }
}
