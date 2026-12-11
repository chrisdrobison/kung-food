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

`KungFood.Interactors/<Slice>/<Slice>Handlers.cs`, for example `Eaters/EaterHandlers.cs`. Its messages are in [`KungFood.Application`](../KungFood.Application/README.md).

## Recipe photos

`RecipePhotos/RecipePhotosHandlers.cs` is the slice of a recipe's photo ([ADR 0033](../../doc/decisions/0033-recipe-photos.md)): add (original stored, record replaced, `MakePhotoVariants` and, for a replaced photo, `RemovePhotoBlobs` published), remove, read an image, make the variants and remove blobs. `MakePhotoVariants` does nothing unless the photo is still processing and is the photo it names, so a retry is safe. One attempt may take `RecipePhotoRules.VariantsBudget`; past it the photo is failed, and `Configure` raises Wolverine's 60-second handler limit above the budget for this message so the limit never ends the work first. `RecipesHandlers` puts the photo on a recipe and its list item and sends `RemovePhotoBlobs` when a recipe with a photo is deleted.

## Tests

Write the spec first ([Specs README](../../tests/KungFood.Specs/README.md)):

```
dotnet test --project tests/KungFood.Specs
```

`ListRecipes` with a `Search` is handled by the same `Handle` as the plain list: blank is `ListAsync`, a longer-than-200 search is the `SearchTooLong` refusal, otherwise `SearchAsync` with the photos added ([ADR 0037](../../doc/decisions/0037-recipe-search.md)).
