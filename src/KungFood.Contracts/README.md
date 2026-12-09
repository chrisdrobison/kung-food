# KungFood.Contracts

The request and response types of the HTTP API. They are the shapes in the OpenAPI document and in the generated TypeScript client.

## References

No project and no package beyond the framework. Only `KungFood.Web` references it (`DependencyRules`).

## Rules

1. A contract type is not a Domain type. The controllers map between the two (`src/KungFood.Web/Mapping/EaterMapping.cs`).
2. A change here changes the API, so update `src/web/openapi.json` and the generated client in the same change ([hard rule 15](../../CLAUDE.md#hard-rules)). The commands are in [CLAUDE.md](../../CLAUDE.md#commands).

## Where things go

One folder per slice, one type per file: `Eaters/EaterSummary.cs`, `Households/HouseholdSummary.cs`.

## Tests

`OpenApiContract` in `KungFood.Web.Tests` fails when `openapi.json` is out of date:

```
dotnet test --project tests/KungFood.Web.Tests
```
