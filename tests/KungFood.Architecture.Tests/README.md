# KungFood.Architecture.Tests

The rules of the layout, as tests. They read the `.csproj` files, the restored package graph and the source files, so they need a restored solution but no running system.

## References

`Domain`, `Application`, `Repositories` and `Interactors`, so a rule can name their types.

## What it enforces

| File | Rule |
|---|---|
| `DependencyRules` | The allowed project references of each project (the diagram in [doc/architecture/projects.md](../../doc/architecture/projects.md) is drawn from this table), package purity, the image library reached only through its port, no data source reachable from Interactors, `HouseholdFiles` the only Interactors type that names `IBlobStore` |
| `AcceptanceRules` | The acceptance tests reference only the AppHost and never name the database or the core |
| `HandlerRules` | One `[WolverineHandler]` class per slice, named `<Slice>Handlers`, only in Interactors |
| `RepositoryRules` | Repositories declares only interfaces, Application none |
| `TransportRules` | Controllers only, declared responses, a policy on every action |
| `WebLayoutRules` | The root of `src/KungFood.Web` holds `Program.cs` and `AssemblyInfo.cs` only |
| `IdentityBoundaryRules` | Identity stays in `KungFood.Web/Auth`, and only `Program.cs` names a data source |
| `HouseholdScopeRules` | Every message and port method is household-scoped or listed in `HouseholdScopeAllowList.cs` |
| `DecisionIndexRules` | Every decision record has a row in `doc/decisions/README.md`, and every row names a file |
| `ProblemRules` | Every refusal declared in Application is turned into a problem by the web project |
| `OneTypePerFile` | One top-level type per file, file-scoped namespaces |

## Rules

1. A new project under `src/` needs an entry in the allow-list in `DependencyRules`, or `Every_source_project_has_a_dependency_rule` fails.
2. Each scan has a test that fails if it finds nothing, so a rule cannot pass on an empty scan. Keep that pattern.

## Where things go

One file per rule family, `<Family>Rules.cs`. The helpers (`SourceTree`, `TypeDeclarations`) are beside them.

## Run

```
./build.ps1 Test-Architecture
```
