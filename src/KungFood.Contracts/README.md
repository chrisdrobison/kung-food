# KungFood.Contracts

The request and response types of the HTTP API. They are the shapes in the OpenAPI document and in the generated TypeScript client.

## References

No project and no package beyond the framework. Under `src/`, only `KungFood.Web` references it (`DependencyRules`); [`tools/sample-data`](../../tools/sample-data/README.md) references it too, so a change of a shape breaks its build.

## Rules

1. A contract type is not a Domain type. The controllers map between the two (`src/KungFood.Web/Mapping/EaterMapping.cs`).
2. A change here changes the API, so update `src/web/openapi.json` and the generated client in the same change ([hard rule 15](../../CLAUDE.md#hard-rules)). The commands are in [CLAUDE.md](../../CLAUDE.md#commands).

## Where things go

One folder per slice, one type per file: `Eaters/EaterDetail.cs`, `Households/HouseholdDetail.cs`.

The photo of a recipe is `Recipes/RecipePhotoDetail.cs` (with `PhotoState` and `PhotoVariantDetail`), an optional `photo` on `RecipeDetail` and `RecipeListItem` that is left out when there is none ([ADR 0033](../../doc/decisions/0033-recipe-photos.md)).

## Tests

`OpenApiContract` in `KungFood.Web.Tests` fails when `openapi.json` is out of date:

```
./build.ps1 Test-Web
```

`Recipes/YieldDetail.cs` is a recipe's yield; `RecipeDetail`, `NewRecipe` and `RecipeUpdate` carry an optional `yield`, `prepMinutes`, `cookMinutes`, `totalMinutes` and `notes`, and `ImportDraftDetail` a structured `parsedYield` and its times in minutes ([ADR 0035](../../doc/decisions/0035-yield-times-and-notes.md)).

`Recipes/RecipeMatchDetail.cs` and `RecipeMatchKind.cs` are the optional `match` on a `RecipeListItem` returned by `GET .../recipes?q=`: where a search matched a recipe (an ingredient line, or a snippet of a note or step), left out when the title matched or the list is not a search ([ADR 0037](../../doc/decisions/0037-recipe-search.md)).

Tags (issue 179): `tags` on `RecipeDetail`, `NewRecipe`, `RecipeUpdate` and `RecipeListItem`, `RecipeTagItem` for the household's tag list, `TagAdded` and `TagRemoved` in `RecipeChangeKind` with `RecipeChangeDetail.Tag`, `Tag` in `RecipeMatchKind`, and `suggestedTags` on `ImportDraftDetail`.
