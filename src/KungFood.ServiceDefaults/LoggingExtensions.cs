using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using Serilog;
using Serilog.Events;

namespace KungFood.ServiceDefaults;

public static class LoggingExtensions
{
    private const string ConsoleTemplate =
        "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    public static TBuilder ConfigureLogging<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        var configuration = builder.Configuration;
        // The static logger is left alone because the tests run several hosts in one process.
        builder.Services.AddSerilog(
            logger =>
            {
                logger
                    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                    .MinimumLevel.Override(
                        "Microsoft.EntityFrameworkCore.Database.Command",
                        LogEventLevel.Warning
                    )
                    .MinimumLevel.Override("Npgsql.Command", LogEventLevel.Warning)
                    .ReadFrom.Configuration(configuration)
                    .Enrich.FromLogContext()
                    .WriteTo.Console(outputTemplate: ConsoleTemplate);

                if (ServiceDefaultsExtensions.ExportsTelemetry(configuration))
                    logger.WriteTo.OpenTelemetry(
                        options =>
                            options.OnBeginSuppressInstrumentation =
                                SuppressInstrumentationScope.Begin,
                        name => configuration[name]
                    );
            },
            preserveStaticLogger: true
        );

        return builder;
    }

    /// <summary>Logs one line when each request ends.</summary>
    public static WebApplication UseRequestLogging(this WebApplication app)
    {
        app.UseSerilogRequestLogging(options =>
        {
            options.Logger = app.Services.GetRequiredService<ILogger>();
            var usualLevel = options.GetLevel;
            options.GetLevel = (context, elapsed, failure) =>
                IsPassingProbe(context, failure) ? LogEventLevel.Debug
                : IsAbandonedProbe(context, failure) ? LogEventLevel.Information
                : usualLevel(context, elapsed, failure);
        });
        return app;
    }

    private static bool IsPassingProbe(HttpContext context, Exception? failure) =>
        failure is null
        && context.Response.StatusCode < StatusCodes.Status500InternalServerError
        && ServiceDefaultsExtensions.IsHealthProbe(context.Request);

    /// <summary>Whether the caller hung up before the probe answered, which Serilog reports as a 500 without its exception.</summary>
    private static bool IsAbandonedProbe(HttpContext context, Exception? failure) =>
        failure is OperationCanceledException
        && context.RequestAborted.IsCancellationRequested
        && ServiceDefaultsExtensions.IsHealthProbe(context.Request);
}
