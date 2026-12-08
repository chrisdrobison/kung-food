# KungFood.RecipePages.Tests

Tests of the recipe page reader on saved pages. No Docker, no network. The pages are in [`src/fixtures/recipe-pages`](../../src/fixtures/recipe-pages/README.md); they are written for these tests with an invented recipe, never copied from a site.

## References

`KungFood.DataSources.RecipePages` only. The reader is built the way the host registers it (`SavedPages`) and used through `IRecipePageReader`; no private code is called.

## Rules

1. Every awkward shape of JSON-LD is a saved page of the same lentil stew, so the assertion is one comparison with `LentilStew.Expected`: a difference of one word or one place in the order fails.
2. A shape too small to need a page (a type spelled with a prefix, a relative image, a duration) is a case in `ReadingAwkwardJsonLd` with the JSON inline.
3. Hostile input is built at run time, never committed (`ReadingPagesWithoutARecipe`).
4. The completeness score is tested with the other domain tests, in `KungFood.Specs/Imports`.

## Run

```
dotnet test --project tests/KungFood.RecipePages.Tests
```
