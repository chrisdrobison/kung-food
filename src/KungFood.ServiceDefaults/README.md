# KungFood.ServiceDefaults

The setup every host shares: logging, OpenTelemetry, health checks, service discovery and HTTP resilience. A host calls `AddServiceDefaults()`, and a web host also calls `UseRequestLogging()`, before any other middleware, and `MapDefaultEndpoints()`.

## References

No project (`DependencyRules`). `KungFood.Web` and `KungFood.Migrator` reference it.

## Rules

Keep to what every host needs. Feature code and data source setup do not belong here.

Code logs through `ILogger<T>`; only `LoggingExtensions.cs` configures Serilog ([ADR 0161](../../doc/decisions/0161-serilog-for-console-and-otlp-logs.md)).

## Where things go

`Extensions.cs`, and `LoggingExtensions.cs` for Serilog and the request log.

## Tests

None of its own. `KungFood.Web.Tests` checks that the health endpoints answer:

```
./build.ps1 Test-Web
```
