# KungFood.Domain

The domain types and the rules that belong to them: `Account`, `ExternalLogin`, `Household`, `Member`, `Eater`, `Invitation`, `CalendarFeed` with `CalendarFeedRules` and the pure `CalendarFeedWriter`, `Import` with its `ImportSnapshot`, `ImportFailure` and the `PageFetchOutcome` a page fetcher returns, `ImportDuplicate` with `DuplicateCheck`, `SourceUrls` and `ContentSimilarity` (the pure check of an import against a household's `RecipeFingerprint`s), `Recipe` with its groups, lines and steps, `RecipeDiff` and the `RecipeChange` types it returns (what changed between two versions of a recipe, in recipe terms), `Blob`, the facts and refusals of an image (`ImageFacts`, `ImageRefusal`, `ImageOutcome<T>`), the model types (`ModelCapability`, `ModelPrice` with its exact cost, `ModelUsage`, `ModelOutcome<T>` a gateway returns, `ModelBudget`, `UsageMonth`, `ModelCall`), and who is asking (`Caller`). Terms follow [the glossary](../../doc/GLOSSARY.md).


A recipe's `RecipeYield`, times and notes are validated by `RecipeRules`; `YieldReader` reads a page's yield words (plain code, [ADR 0035](../../doc/decisions/0035-yield-times-and-notes.md)).

## References

`KungFood.Kitchen` only. It resolves no Wolverine, EF Core, Npgsql, ASP.NET Core or Aspire package (`The_core_resolves_no_messaging_database_or_web_packages` in `DependencyRules`).

## Rules

1. Plain C# types in native .NET types, with no framework attributes.
2. Only the household handlers make a `Caller`; nothing else may write `new Caller(` (`Only_the_household_handlers_make_a_Caller` in `HouseholdScopeRules`).
3. `IHouseholdScoped` is the marker for a command or query that acts in one household. It is defined here and implemented by messages in `KungFood.Application`.

## Where things go

One folder per slice, one type per file: `Eaters/Eater.cs`, `Eaters/EaterRules.cs`, `Recipes/Recipe.cs`, `Households/Caller.cs`, `Invitations/InvitationRules.cs`.

## Tests

No project of its own. Specs call its public API directly:

```
./build.ps1 Test-Specs
```

`Recipes/RecipeSearchDocument.cs` is the plain text a recipe is searched by (title, ingredient lines, notes and steps), `RecipeMatch` and `RecipeMatchKind` say where a search matched, and `RecipeSnippet` cuts a note or step to at most 120 characters around the query ([ADR 0037](../../doc/decisions/0037-recipe-search.md)).

`Recipes/TagKey.cs` is the one rule for "the same tag" (lower case, accents removed), `RecipeTags.cs` the label rules (1 to 40 characters, at most 20, no comma or control character, no repeat by key) and `Suggest`, which turns a page's keywords, categories and cuisines into suggested tags; `TagAdded` and `TagRemoved` are the history's changes ([ADR 0038](../../doc/decisions/0038-recipe-tags.md)).

`Text/TextKey.cs` is the shared "same text" rule (`Clean`, `Of`) that `TagKey` and a cookbook's name key use. `Cookbooks/` holds `Cookbook` (the recipe ids in the cookbook's own order), `CookbookRules` (name 1 to 80, description 500, at most 500 recipes, `IsReorderingOf`), and the read shapes `CookbookListing`, `CookbookContents` and `CookbookRef` ([ADR 0041](../../doc/decisions/0041-cookbooks.md)).

`CookLog/` is the cook log ([ADR 0045](../../doc/decisions/0045-cook-log.md)): `CookLogEntry` (the date cooked as a `DateOnly`, the exact `Rational` scale, the verdicts), `EaterVerdict` with the `Verdict` values, `CookLogRules` (note limits, the date rule, the scale rule, `SortNewestFirst` and `Summarise`), `CookLogSummary` with `LatestVerdict`, and `RecipeLastCooked` for the list. `Recipe.CookLog` and `RecipeListing.LastCookedOn` are filled by handlers and are not part of any version.

`Shopping/` is the shopping list ([ADR 0048](../../doc/decisions/0048-shopping-list.md)): `ShoppingList` of `ShoppingItem`s (catalogue food id matched when added, name, checked) each with `ShoppingContribution`s (recipe, line text, exact scaled `Quantity`, exact scale). `ShoppingListRules` are the pure changes (add and merge by food, replace a recipe's share, check, delete, clear) and `View`, which groups by `FoodAisle` and works out each item's `ShoppingAmount` with `ShoppingSum`; `ShoppingEntries` makes entries from recipe lines and typed text through the catalogue matcher.

`Planning/` is the week plan ([ADR 0051](../../doc/decisions/0051-week-plan-by-hand.md)): `WeekPlan` (a Monday and its meals), `PlannedMeal` (a recipe at an exact `Rational` scale, or eating out; eater ids, a note, a dense position in its day; the recipe title kept as planned), `WeekPlanRules` (add, change, place, remove, the limits of 12 meals a day and a 200-character note, and `View`, which drops eaters who left and marks a recipe that is gone) `MarkAddedToShopping` (when the week was put on the shopping list, [ADR 0052](../../doc/decisions/0052-shopping-list-from-a-week.md)), `LeftoversProblem` and `WeekPlanRules.FindLeftoversProblem`, `SetScale` and `CountLeftovers` (leftovers of a recipe meal of the same week, after it, removed with it, [ADR 0053](../../doc/decisions/0053-leftovers-in-the-week-plan.md)), `WeekShopping` (the exact sum of a recipe's meals' scales, as a `WeekRecipeScale`) and the read shapes `WeekPlanView` and `PlannedMealView`.

`Data/` holds every data file the app reads, embedded as `KungFood.Domain.Data.<file>`; `Data/README.md` says where each comes from.

`Foods/` is the food catalogue ([ADR 0044](../../doc/decisions/0044-food-catalogue.md)): `Food`, `FoodCategory`, `FoodAisle`, the embedded seed `Data/foods.json` read by `FoodSeed`, `FoodCatalogue` (the index and the pure matcher, `Match`), `FoodKey` (folding and singular words) and `FoodDescriptors` (the fixed leading words and trailing phrases). `Recipes/RecipeFoods.cs` sets a line's `KnownFood` and lists the matched lines; the match is never stored on the recipe.
