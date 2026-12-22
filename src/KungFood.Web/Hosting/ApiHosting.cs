using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace KungFood.Web.Hosting;

internal static class ApiHosting
{
    public static WebApplicationBuilder AddApi(this WebApplicationBuilder builder)
    {
        // JSON only, in both directions.
        builder.Services.AddControllers(options =>
        {
            options.Filters.Add(new ProducesAttribute("application/json"));
            options.Filters.Add<ProblemDetailsResultFilter>();
        });

        builder.Services.AddProblemDetails();

        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer(
                (document, _, _) =>
                {
                    document.Info.Title = "Kung Food";
                    // The request's own address would make the document differ between machines.
                    document.Servers = null;
                    return Task.CompletedTask;
                }
            );

            // Identity builds the WebAuthn options itself, so only their shape is known: a JSON object.
            options.AddSchemaTransformer(
                (schema, context, _) =>
                {
                    if (context.JsonTypeInfo.Type == typeof(JsonElement))
                    {
                        schema.Type = JsonSchemaType.Object;
                        schema.Description =
                            "A JSON object whose members the WebAuthn specification defines.";
                    }

                    // A serving time is written as HH:mm by its own converter, which the generator cannot see.
                    if (context.JsonTypeInfo.Type == typeof(TimeOnly))
                    {
                        schema.Type = JsonSchemaType.String;
                        schema.Format = null;
                        schema.Pattern = "^([01][0-9]|2[0-3]):[0-5][0-9]$";
                    }

                    // An enum that names its own string converter is written as its names; the generator leaves the type off.
                    if (
                        context.JsonTypeInfo.Type.IsEnum
                        && context.JsonTypeInfo.Type.IsDefined(
                            typeof(JsonConverterAttribute),
                            inherit: false
                        )
                    )
                        schema.Type = JsonSchemaType.String;

                    return Task.CompletedTask;
                }
            );
        });

        return builder;
    }

    /// <summary>Gives a problem details body to a bodiless routing 404 or 405.</summary>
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
            app.MapScalarApiReference(options =>
                    options
                        .WithTitle("Kung Food")
                        // Each of these sends to, or advertises, Scalar's own service.
                        .HideDeveloperTools()
                        .DisableAgent()
                        .DisableMcp()
                        .DisableTelemetry()
                )
                .AllowAnonymous();
        }

        return app;
    }
}
