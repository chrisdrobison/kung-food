# KungFood.ServiceDefaults

The setup every host shares: OpenTelemetry, health checks, service discovery and HTTP resilience. A host calls `AddServiceDefaults()`, and a web host also calls `MapDefaultEndpoints()`.

## References

No project (`DependencyRules`). `KungFood.Web` and `KungFood.Migrator` reference it.

## Rules

Keep to what every host needs. Feature code and data source setup do not belong here.

## Where things go

`Extensions.cs`.

## Tests

None of its own. `KungFood.Web.Tests` checks that the health endpoints answer:

```
dotnet test --project tests/KungFood.Web.Tests
```
