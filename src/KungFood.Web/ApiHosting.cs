using Microsoft.AspNetCore.Mvc;
using Scalar.AspNetCore;

namespace KungFood.Web;

internal static class ApiHosting
{
    public static WebApplicationBuilder AddApi(this WebApplicationBuilder builder)
    {
        // JSON only, in both directions.
        builder.Services.AddControllers(options =>
        {
            options.Filters.Add(new ProducesAttribute("application/json"));
        });

        builder.Services.AddProblemDetails();

        builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Kung Food";
            // The request's own address would make the document differ between machines.
            document.Servers = null;
            return Task.CompletedTask;
        }));

        return builder;
    }

    // Gives a problem details body to a 404 or 405 that routing writes with no body.
    public static WebApplication UseApi(this WebApplication app)
    {
        app.UseStatusCodePages();
        return app;
    }

    public static WebApplication MapApi(this WebApplication app)
    {
        app.MapControllers();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference(options => options
                .WithTitle("Kung Food")
                // Each of these sends to, or advertises, Scalar's own service.
                .HideDeveloperTools()
                .DisableAgent()
                .DisableMcp()
                .DisableTelemetry());
        }

        return app;
    }
}
