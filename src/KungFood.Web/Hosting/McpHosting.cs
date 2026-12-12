using KungFood.Web.Auth;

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
                AccessTokenAuthentication
            >(AccessTokenAuthentication.SchemeName, _ => { });
        builder
            .Services.AddAuthorizationBuilder()
            .AddPolicy(McpAccessPolicy.Name, policy =>
                policy
                    .AddAuthenticationSchemes(AccessTokenAuthentication.SchemeName)
                    .RequireAuthenticatedUser()
            );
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
                    "Kung Food is a household's recipes, meal plan and shopping list. These tools only read; they change nothing. "
                    + "Amounts come already worked out for the scale and units asked for: use them as given.";
            })
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<Mcp.RecipeTools>()
            .WithTools<Mcp.PlanTools>()
            .WithTools<Mcp.ShoppingTools>();
        return builder;
    }

    public static WebApplication MapMcpEndpoint(this WebApplication app)
    {
        app.MapMcp(Path).RequireAuthorization(McpAccessPolicy.Name);
        return app;
    }
}
