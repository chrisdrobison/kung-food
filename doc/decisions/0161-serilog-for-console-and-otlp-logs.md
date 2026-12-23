# 0161: Serilog writes the console and OTLP logs

Date: 2026-12-21. Status: accepted.

## Context

.NET's own logger wrote every log, to the console and through the OpenTelemetry SDK. With no `appsettings.json` its level was Information for everything, so one API request made about nine lines: started, endpoint, route, action, result, finished.

## Decision

1. **Serilog is the only logger** of the API and the migrator, set up once in `KungFood.ServiceDefaults` (`LoggingExtensions`). Code still logs through `ILogger<T>` and names no Serilog type.
2. **Two sinks**: the console, and OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. The OTLP sink reads the same `OTEL_*` settings as the traces and metrics, which stay on the OpenTelemetry SDK.
3. **One line for each request**, written when it ends, with the method, path, status and time (`UseRequestLogging`, first in the pipeline). `Microsoft.AspNetCore` logs from Warning up.
4. **A health probe that passes is logged at Debug**, so it is not shown. A failing one is an Error like any 5xx. One whose caller hung up first is logged at Information: Serilog writes it as a 500, but it says nothing about the server.
5. **SQL is logged from Warning up.** EF Core and Npgsql each logged every command at Information. The traces still carry each command's text, and setting `Serilog:MinimumLevel:Override:Npgsql.Command` to `Information` logs it again.
6. **Levels come from the `Serilog` configuration section.** `Logging` is no longer read.

## Costs accepted

1. A host that set `Logging__LogLevel__*` must use `Serilog__MinimumLevel__*`.
2. An unhandled exception is logged twice: on the request's line, and by ASP.NET Core.

## Not chosen

1. **Serilog for the console only, with the SDK exporting logs** (`writeToProviders`). Two pipelines with two sets of levels.
2. **Keeping .NET's logger and raising the level of `Microsoft.AspNetCore`.** That leaves no line for a request at all.
