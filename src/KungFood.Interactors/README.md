# KungFood.Interactors

The use cases: one Wolverine handler class per slice, and `AddKungFoodInteractors`, which registers Wolverine and discovers them.

## References

`Application`, `Domain`, `Kitchen`, `Repositories` and the `WolverineFx` package. It never references a data source (`Interactors_cannot_reference_a_data_source`) and resolves no EF Core, Npgsql, ASP.NET Core or Aspire package (`Interactors_hold_Wolverine_and_resolve_no_database_web_or_orchestration_packages`).

## Rules

1. One `[WolverineHandler]` class per slice, named `<Slice>Handlers`, with one `Handle` per message. Handlers live only here (`HandlerRules`, [hard rule 12](../../CLAUDE.md#hard-rules)).
2. Handlers reach the outside world through ports only. One slice does not call another slice's handler.
3. Only the household handlers make a `Caller` (`Only_the_household_handlers_make_a_Caller`).
4. Time comes from an injected `TimeProvider`, never `DateTime.UtcNow`; `AddKungFoodInteractors` registers the system clock unless a host (a spec) registered one first.
5. An adapter is internal to its data source, so each port that has one is listed in `InteractorServices.cs` for service location.

## Where things go

`KungFood.Interactors/<Slice>/<Slice>Handlers.cs`, for example `Eaters/EatersHandlers.cs`. Its messages are in [`KungFood.Application`](../KungFood.Application/README.md).

## Slice notes

A slice that has rules of its own keeps them in `<Slice>/README.md` beside its handlers: what someone changing the slice must know and no ADR says. Record such a rule there and nowhere else ([hard rule 6](../../CLAUDE.md#hard-rules)). Today: [AccessTokens](AccessTokens/README.md), [Archives](Archives/README.md), [Calendar](Calendar/README.md), [CookLog](CookLog/README.md), [CookbookSharing](CookbookSharing/README.md), [Cookbooks](Cookbooks/README.md), [Eaters](Eaters/README.md), [Export](Export/README.md), [Foods](Foods/README.md), [Imports](Imports/README.md), [Models](Models/README.md), [Planning](Planning/README.md), [RecipePhotos](RecipePhotos/README.md), [Storage](Storage/README.md), [Recipes](Recipes/README.md), [Shopping](Shopping/README.md).

## Tests

Write the spec first ([Specs README](../../tests/KungFood.Specs/README.md)):

```
./build.ps1 Test-Specs
```
