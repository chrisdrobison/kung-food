using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Domain.Cookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class CookbooksUnderRowLevelSecurity
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    [Arguments("Cookbooks")]
    [Arguments("CookbookRecipes")]
    public async Task The_application_role_reads_a_household_s_rows_only_when_the_session_names_that_household(
        string table
    )
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var cookbook = (
            await App.Send<Result<Cookbook>>(new CreateCookbook(sam, "Weeknights", null))
        ).Value;
        var recipe = (
            await App.Send<Result<Domain.Recipes.Recipe>>(
                new Application.Recipes.CreateRecipe(sam, "Pie", [], [])
            )
        ).Value;
        await App.Send<Result>(new AddRecipeToCookbook(sam, cookbook.Id, recipe.Id));
        var mine = $"""SELECT count(*) FROM "{table}" WHERE "HouseholdId" = @household""";

        await Assert.That(await Count(mine, sam.HouseholdId, session: null)).IsEqualTo(0L);
        await Assert
            .That(await Count(mine, sam.HouseholdId, session: alex.HouseholdId))
            .IsEqualTo(0L);
        await Assert
            .That(await Count(mine, sam.HouseholdId, session: sam.HouseholdId))
            .IsEqualTo(1L);
    }

    private async Task<long> Count(string sql, Guid household, Guid? session)
    {
        await using var app = await Databases.Open(App.System, Databases.AppResource);
        await using var transaction = await app.BeginTransactionAsync();
        if (session is { } named)
            await Databases.Run(
                app,
                "SELECT set_config('kungfood.household_id', @session, true)",
                ("session", named.ToString())
            );
        return await Databases.Scalar<long>(app, sql, ("household", household));
    }
}
