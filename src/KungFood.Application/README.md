# KungFood.Application

The messages of the system: commands, queries, their results and the refusals a use case can give. It holds no handlers and no ports.

## References

`KungFood.Domain` and `KungFood.Kitchen`. The only package it resolves is FluentResults (`Application_resolves_FluentResults_and_no_other_package`). It declares no interface (`KungFood_Application_declares_no_interface`).

## Rules

1. A command or query that acts in a household carries a `Caller` and implements `IHouseholdScoped`. One that does not is listed with a reason in `HouseholdScopeAllowList.cs` (`HouseholdScopeRules`, [ADR 0007](../../doc/decisions/0007-household-scoping.md)).
2. A refusal is its own `Error` class. `KungFood.Web` must turn each one into a problem, and each problem type is listed in [doc/problems.md](../../doc/problems.md) (`ProblemRules`).

## Where things go

`KungFood.Application/<Slice>/`, one record or error per file: `Eaters/AddEater.cs`, `Eaters/NoSuchEater.cs`. The handlers are in [`KungFood.Interactors`](../KungFood.Interactors/README.md).

`RecipePhotos/` holds the photo's commands (`AddRecipePhoto`, `RemoveRecipePhoto`), its query (`GetRecipePhotoImage`), the background messages (`MakePhotoVariants`, `RemovePhotoBlobs`) and its refusals ([ADR 0033](../../doc/decisions/0033-recipe-photos.md)).

## Tests

No project of its own. The use cases in Integration send these messages:

```
./build.ps1 Test-Integration
```
