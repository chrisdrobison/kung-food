using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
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
            options.Filters.Add<RefusalsAsProblemDetails>();
        });

        builder.Services.AddProblemDetails();

        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Kung Food";
                // The request's own address would make the document differ between machines.
                document.Servers = null;
                return Task.CompletedTask;
            });

            // Identity builds the WebAuthn options itself, so only their shape is known: a JSON object.
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (context.JsonTypeInfo.Type == typeof(JsonElement))
                {
                    schema.Type = JsonSchemaType.Object;
                    schema.Description = "A JSON object whose members the WebAuthn specification defines.";
                }

                return Task.CompletedTask;
            });
        });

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
            app.MapOpenApi().AllowAnonymous();
            app.MapScalarApiReference(options => options
                .WithTitle("Kung Food")
                // Each of these sends to, or advertises, Scalar's own service.
                .HideDeveloperTools()
                .DisableAgent()
                .DisableMcp()
                .DisableTelemetry())
                .AllowAnonymous();
        }

        return app;
    }
}
