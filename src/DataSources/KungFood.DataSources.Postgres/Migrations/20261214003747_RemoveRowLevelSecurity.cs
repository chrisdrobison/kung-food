using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261214003747_RemoveRowLevelSecurity : Migration
{
    private static readonly string[] HouseholdIdTables =
    [
        "HouseholdMembers", "Eaters", "Invitations", "Recipes", "RecipeIngredientGroups",
        "RecipeIngredientLines", "RecipeStepGroups", "RecipeSteps", "RecipeVersions",
        "StepIngredientLinks", "Imports", "ModelCalls", "RecipePhotos", "RecipeSearch",
        "ArchiveRestores", "Cookbooks", "CookbookRecipes", "CookLogEntries", "CookLogVerdicts",
        "ShoppingLists", "ShoppingItems", "ShoppingContributions", "WeekPlans", "PlannedMeals",
        "EaterFoodExclusions", "CalendarFeeds", "AccessTokens",
    ];

    private static readonly (string Name, string Type, string Body)[] Functions =
    [
        (
            "kungfood_household_id",
            "uuid",
            "nullif(current_setting('kungfood.household_id', true), '')::uuid"
        ),
        (
            "kungfood_account_id",
            "uuid",
            "nullif(current_setting('kungfood.account_id', true), '')::uuid"
        ),
        (
            "kungfood_invitation_token_hash",
            "bytea",
            "decode(nullif(current_setting('kungfood.invitation_token_hash', true), ''), 'hex')"
        ),
        (
            "kungfood_calendar_secret_hash",
            "bytea",
            "decode(nullif(current_setting('kungfood.calendar_secret_hash', true), ''), 'hex')"
        ),
        (
            "kungfood_access_token_hash",
            "bytea",
            "decode(nullif(current_setting('kungfood.access_token_hash', true), ''), 'hex')"
        ),
    ];

    private static readonly (string Table, string Policy, string Column, string Function)[] NarrowPolicies =
    [
        ("HouseholdMembers", "own_memberships_read", "AccountId", "kungfood_account_id"),
        ("Invitations", "find_by_token_hash", "TokenHash", "kungfood_invitation_token_hash"),
        ("CalendarFeeds", "find_by_secret_hash", "SecretHash", "kungfood_calendar_secret_hash"),
        ("AccessTokens", "find_by_secret_hash", "SecretHash", "kungfood_access_token_hash"),
    ];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, policy, _, _) in NarrowPolicies)
            migrationBuilder.Sql($"""DROP POLICY {policy} ON "{table}";""");

        foreach (var table in (string[])["Households", .. HouseholdIdTables])
            migrationBuilder.Sql(
                $"""
                DROP POLICY household_isolation ON "{table}";
                ALTER TABLE "{table}" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "{table}" DISABLE ROW LEVEL SECURITY;
                """);

        foreach (var (name, _, _) in Functions)
            migrationBuilder.Sql($"DROP FUNCTION public.{name}();");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (name, type, body) in Functions)
            migrationBuilder.Sql(
                $$"""
                CREATE FUNCTION public.{{name}}() RETURNS {{type}}
                    LANGUAGE sql STABLE
                    AS $$ SELECT {{body}} $$;
                """);

        migrationBuilder.Sql(
            """
            ALTER TABLE "Households" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Households" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "Households"
                USING ("Id" = public.kungfood_household_id())
                WITH CHECK ("Id" = public.kungfood_household_id());
            """);

        foreach (var table in HouseholdIdTables)
            migrationBuilder.Sql(
                $"""
                ALTER TABLE "{table}" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "{table}" FORCE ROW LEVEL SECURITY;
                CREATE POLICY household_isolation ON "{table}"
                    USING ("HouseholdId" = public.kungfood_household_id())
                    WITH CHECK ("HouseholdId" = public.kungfood_household_id());
                """);

        foreach (var (table, policy, column, function) in NarrowPolicies)
            migrationBuilder.Sql(
                $"""
                CREATE POLICY {policy} ON "{table}" FOR SELECT
                    USING ("{column}" = public.{function}());
                """);
    }
}
