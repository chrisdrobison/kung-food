# KungFood.Web.Tests

Tests of the API host, run in process through `Microsoft.AspNetCore.Mvc.Testing`. No Docker and no database: the host is built with its infrastructure replaced.

## References

`KungFood.Web` (it sees internals through `InternalsVisibleTo`).

## Rules

1. `OpenApiContract` compares the served document with `src/web/openapi.json`. Update the file in the same change as the API ([hard rule 15](../../CLAUDE.md#hard-rules)); the command is in [CLAUDE.md](../../CLAUDE.md#commands).
2. A test that needs a real database or the AppHost belongs in `KungFood.Integration.Tests`.

## Where things go

One file per behaviour: `ProtectingTheApi.cs`, `ServingTheWebApp.cs`, `ApiDocumentation.cs`. `BuiltSite.cs` builds the host.

## Run

```
dotnet test --project tests/KungFood.Web.Tests
```
