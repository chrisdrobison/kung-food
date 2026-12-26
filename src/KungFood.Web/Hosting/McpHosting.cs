using KungFood.Domain.AccessTokens;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authorization;

namespace KungFood.Web.Hosting;

internal static class McpHosting
{
    public const string Path = "/mcp";

    public static WebApplicationBuilder AddMcp(this WebApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder
            .Services.AddAuthentication()
            .AddScheme<
                Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
                AccessTokenAuthenticationHandler
            >(AccessTokenAuthenticationHandler.SchemeName, _ => { });
        builder
            .Services.AddAuthorizationBuilder()
            .AddPolicy(McpAccessPolicy.Name, policy =>
                policy
                    .AddAuthenticationSchemes(AccessTokenAuthenticationHandler.SchemeName)
                    .RequireAuthenticatedUser()
            )
            .AddPolicy(McpAccessPolicy.ChangeShoppingList, policy =>
                policy
                    .AddAuthenticationSchemes(AccessTokenAuthenticationHandler.SchemeName)
                    .RequireAuthenticatedUser()
                    .AddRequirements(
                        new McpPermissionRequirement(AccessTokenPermissions.ChangeShoppingList)
                    )
            )
            .AddPolicy(McpAccessPolicy.ChangeWeekPlan, policy =>
                policy
                    .AddAuthenticationSchemes(AccessTokenAuthenticationHandler.SchemeName)
                    .RequireAuthenticatedUser()
                    .AddRequirements(
                        new McpPermissionRequirement(AccessTokenPermissions.ChangeWeekPlan)
                    )
            )
            .AddPolicy(McpAccessPolicy.ChangeRecipes, policy =>
                policy
                    .AddAuthenticationSchemes(AccessTokenAuthenticationHandler.SchemeName)
                    .RequireAuthenticatedUser()
                    .AddRequirements(
                        new McpPermissionRequirement(AccessTokenPermissions.ChangeRecipes)
                    )
            )
            .AddPolicy(McpAccessPolicy.ChangeCookLog, policy =>
                policy
                    .AddAuthenticationSchemes(AccessTokenAuthenticationHandler.SchemeName)
                    .RequireAuthenticatedUser()
                    .AddRequirements(
                        new McpPermissionRequirement(AccessTokenPermissions.ChangeCookLog)
                    )
            );
        builder.Services.AddScoped<IAuthorizationHandler, McpPermissionHandler>();
        builder
            .Services.AddMcpServer(options =>
            {
                options.ServerInfo = new()
                {
                    Name = "kung-food",
                    Title = "Kung Food",
                    Version = "1",
                };
                options.ServerInstructions =
                    "Kung Food is a household's recipes, cookbooks, meal plan and shopping list. Most tools only read and change nothing; get_planning_context, propose_week_plan and validate_week_plan read and save nothing. "
                    + "update_shopping_list, listed only for a token made to change the shopping list, adds, checks off and removes items; it removes only when the person has agreed. "
                    + "commit_week_plan, listed only for a token made to change the meal plan, adds meals to a week and never moves or removes one, and refuses a meal with an allergy conflict, so check a plan with validate_week_plan first; add only what the person has agreed to. "
                    + "save_recipe, listed only for a token made to add and change recipes, makes a recipe from ingredient lines as a cook would write them, which the server reads, or replaces a whole recipe you read with get_recipe; every change is kept as a version the person can restore, and it never deletes a recipe or touches its photo. "
                    + "set_recipe_tags, listed only for a token made to add and change recipes, changes only a recipe's tags, so use it and not save_recipe for tags. "
                    + "import_recipe, listed only for a token made to add and change recipes, sends a web address or recipe text to the app's import and waits briefly for the draft; it saves no recipe, because the member reviews and saves the draft in the app. "
                    + "log_cook, listed only for a token made to change the cook log, records one cook of a recipe with a date, an exact scale, a note and a verdict per eater (ids from get_week_plan); it adds an entry and never changes or deletes one. "
                    + "Save only what the person has agreed to, and tell them to check any line the answer says it was unsure of. "
                    + "Amounts come already worked out for the scale and units asked for: use them as given.";
            })
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<Mcp.RecipeTools>()
            .WithTools<Mcp.ImportTools>()
            .WithTools<Mcp.PlanTools>()
            .WithTools<Mcp.ShoppingTools>()
            .WithTools<Mcp.CookLogTools>()
            .WithTools<Mcp.CookbookTools>()
            .AddAuthorizationFilters();
        return builder;
    }

    public static WebApplication MapMcpEndpoint(this WebApplication app)
    {
        app.MapMcp(Path).RequireAuthorization(McpAccessPolicy.Name);
        return app;
    }
}
