# KungFood.DataSources.RecipePages

The recipe page adapter. It turns a page's HTML into an `ExtractedRecipe` from schema.org JSON-LD first and microdata second, then gives its ingredient lines the headings of a WP Recipe Maker or Tasty Recipes card, or of plain lists, when their lines match exactly, using AngleSharp for the HTML and a hand-written walker over `System.Text.Json` for JSON-LD ([ADR 0021](../../../doc/decisions/0021-recipe-page-reader.md)). `BuildImportDraft` in the `Imports` slice calls it on the decoded snapshot of a fetched page.

## References

`Domain` and `Repositories` only. It never references `Application` (`DependencyRules`). No other project may resolve AngleSharp (`The_HTML_parser_is_reached_only_through_the_port`).

## Rules

1. `AngleSharpRecipePageReader` implements `IRecipePageReader`. It is `internal sealed`, registered by `AddKungFoodRecipePages`, and no AngleSharp type crosses the port.
2. It does no I/O and never throws: no recipe is `null`, and so is any text it cannot read.
3. Text is cleaned (entities, tags, whitespace) and never reworded, reordered or merged. A line that is empty after cleaning is dropped.
4. The first Recipe with a name, an ingredient or a step wins. A block of JSON-LD that does not parse is skipped.
5. Ingredient groups are all or nothing: the structured lines are the authority and are never changed, dropped or reordered; a card that does not match line for line gives one unnamed group.
6. Limits: a page of 16 million characters, a JSON-LD block of 4 million, 64 levels of JSON, and a time limit on every regular expression.

7. `AngleSharpReadableText` implements `IReadableTextExtractor`: the page's visible text for a model, at most `ReadableText.MaxCharacters` (24,000) characters, with scripts, styles, navigation, forms, side columns, comment sections and hidden elements dropped and a block ending a line ([ADR 0025](../../../doc/decisions/0025-model-fallback-for-imports.md)). A page with under 300 characters of it gives the title and description of its video when it carries YouTube's data ([ADR 0164](../../../doc/decisions/0164-youtube-videos-are-read-with-yt-dlp.md)), else its description tag when that has 300 or more ([ADR 0162](../../../doc/decisions/0162-an-import-ignores-robots-txt.md)). Same promises: no I/O, never throws, an empty string for nothing visible.

## Where things go

`AngleSharpRecipePageReader.cs` is the adapter. `JsonLdRecipeReader.cs` finds the Recipe node, `JsonLdRecipeMapper.cs` reads its parts and `JsonLdNodes.cs` holds the `@type` and `@id` conventions. `MicrodataRecipeReader.cs` is the microdata walker. `IngredientGroupRecovery.cs` matches a plugin card with the structured lines; `WprmIngredientGroups.cs` and `TastyIngredientGroups.cs` read the two plugins' markup into `PageIngredientGroup`s, and `PlainIngredientGroups.cs` any other page's lists; `HeadedLists.cs` is the list under a bold paragraph that the last two share. `TextCleaner.cs`, `IsoDuration.cs`, `PageUrls.cs` and `StepSectionsBuilder.cs` are the shared helpers. `AngleSharpReadableText.cs` is the visible-text reader. `RecipePagesServices.cs` is the registration.

## Tests

`tests/KungFood.RecipePages.Tests` reads the saved pages in `src/fixtures/recipe-pages`. No Docker.

```
./build.ps1 Test-RecipePages
```

The readers also take `keywords`, `recipeCategory` and `recipeCuisine` (a string or a list, split at commas) into `ExtractedRecipe.Keywords`, `Categories` and `Cuisines`, from JSON-LD and from `itemprop` in microdata ([ADR 0038](../../../doc/decisions/0038-recipe-tags.md)).
