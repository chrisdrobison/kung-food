# 0044: A food catalogue of known foods and other names, matched to ingredient lines by code when a recipe is read

Date: 2026-12-10. Status: accepted.

## Context

Issue 192, the first slice of epic 14 (the food master, [plan 04](../plans/04-measurement-and-scaling.md)). A line says "2 green onions" and a search says "scallions". The slice gives the app a list of foods with the other names they go by, a way to say which food a line is about, and a search that uses it. Out of scope: densities, gram weights, USDA ids, nutrition, package sizes, substitutions, the form of a food (canned, dried, cooked, frozen), per-household foods and anything a model does.

## Decision

1. **The catalogue is a checked-in file.** `src/KungFood.Domain/Foods/foods.json` is an embedded resource: for each food an id (a slug such as `green-onion`), a name, other names, a category and an aisle. Categories (`FoodCategory`, 21) and aisles (`FoodAisle`, 13) are small fixed lists in the domain. It was written for this slice, not taken from a dataset: foods people cook with, plain names, no brands. `FoodSeed` reads it; `FoodCatalogue` is the in-memory index.
2. **The tables are shared reference data.** `Foods` (id, name, category, aisle), `FoodNames` (food id, position, other name) and `FoodSeedStates` (one row: the hash of the seed the tables were loaded from) hold no household data and have no `HouseholdId` and no row-level-security policy. [Hard rule 5](../../CLAUDE.md) is met because nothing here is read or written for a household: no household data goes in, none comes out, and the port `IFoodCatalogue` takes no household (it is listed in the household-scope allow-list with that reason, and the three tables are in `NotHouseholdScoped` in the row-level-security guard, see [ADR 0013](0013-row-level-security.md)). The app role is granted read only on `Foods` and `FoodNames` and nothing on `FoodSeedStates`; only the migrator writes them.
3. **The migrator loads the seed on every run.** After the migrations it upserts foods by id, replaces a food's other names when they differ, deletes foods and names no longer in the file, and stores the seed's hash, in one transaction. A second run on the same file writes nothing and does not touch `LoadedAt`.
4. **One port, loaded once.** `IFoodCatalogue.GetAsync` in `KungFood.Repositories` returns a `FoodCatalogue`. The Postgres adapter reads the tables once, keeps the result in memory for the life of the process and does not cache a failed read; the fakes project has an in-memory one over the same seed. A change to the seed reaches the API on its next start, after the migrator has run (the AppHost makes the API wait for it).
5. **The matcher is code, in `KungFood.Domain/Foods`.** It takes the food text of a line (the line's `food`, or what the line parser reads from its text) and answers a food or nothing. In order:
   1. Take the text without parentheses and cut it at the first comma or semicolon.
   2. Fold it as `TextKey` does (case and accents) and split it into words; each word is made singular (`tomatoes` to `tomato`, `berries` to `berry`, `leaves` to `leaf`, a few more rules, never a short word).
   3. Drop a trailing phrase from a fixed list ("to taste", "for garnish", "divided").
   4. If the whole phrase is a name of a food, that is the food. Names are the food's name and its other names, folded the same way; the catalogue refuses to load when two foods share a name.
   5. Otherwise drop every leading descriptor from a fixed list of words that cannot change the food ("fresh", "large", "chopped", "unsalted", "boneless") and look the rest up the same way. Nothing dropped, or nothing left, is no match.
   6. Otherwise no food.
   The longest name wins because the whole remainder must be a name: "brown sugar", "coconut milk", "peanut butter" and "chicken stock" are foods of their own and are never read as sugar, milk, butter or chicken. A word that can change the food ("ground", "dried", "hot", "whole", a colour) is not a descriptor, so such foods are in the catalogue under their full names. When in doubt the answer is nothing: a wrong food is worse than none.
6. **Not stored on the recipe, so nothing else changes.** The recipe tables, versions, JSON-LD export and archive format are untouched, and a recipe saved earlier is named the same as one saved now. The handlers for reading, creating, updating and restoring a recipe set `IngredientLine.KnownFood` before returning (the catalogue is read before the handler returns, never lazily), and `RecipeDetail` lines carry an optional `knownFood` (id, name, category, aisle). The OpenAPI golden and the generated client change with it.
7. **Search finds a recipe by any name of a food on its lines.** The search document ([ADR 0037](0037-recipe-search.md)) gets four columns: the ids of the matched lines, each line's food names folded (name and other names), the words of those names, each once, as a weight C `tsvector` (so a food name never outranks the line itself or a title, however many names repeat a word) and as one text for trigrams, with a GIN index on each. `KeepSearchableAsync` writes them in the same transaction as the document, from the matcher, after fetching the catalogue and before the household transaction opens (one connection is enough). `SearchAsync` matches the vector or the trigram text as well as the old ones, ranks with both vectors, and when the best part is a food name it shows the line itself as the match (kind `Ingredient`). No extension is added; Postgres full-text and trigrams only. Accepted cost: a query whose words are split between a line's own text and its food's names ("fresh scallions") finds the recipe only through whichever side holds all of them.
8. **Recipes saved earlier are found without saving them again, and stay right when the seed changes.** The migrator, in the same transaction as the load, compares the stored hash (SHA-256 over the matcher version, the number of descriptors and the sorted content of the seed) with the file's. When they differ, or none is stored (the first run, so every recipe saved before this change), it clears the food columns, reads every ingredient line, runs the matcher and writes the columns again, then stores the hash. The read crosses households, so the three tables are released from forced row-level security for the rebuild and forced again before the commit; the migrator is the only code that does this. Changing a matcher rule or the descriptor list means bumping `FoodCatalogue.MatcherVersion`.
9. **The web app shows it quietly.** A matched line in the recipe view carries `data-food-id`, a title and a visually hidden description with the food's name and aisle ("Green onion, produce"). Nothing is restyled. The offline search of recipes kept on the device is unchanged, because the catalogue is not kept on the device.

## Consequences

- Searching "scallions" finds "2 green onions", and the result says which line matched.
- A food the catalogue lacks matches nothing and behaves as before; growing the list is a change to one file and a migrator run.
- Quantity maths is untouched; a food in the catalogue has no density, so no volume-to-weight arithmetic comes from it yet.
- The match is recomputed on every read of a recipe: about one dictionary lookup per line.
- Because the match depends on the seed and the rules, the stored search columns are derived data: the hash is the guard that rebuilds them, and the tables can be rebuilt from the recipes at any time.

## Checks

- Specs: the matcher on the rules above, the hard negatives, the parser's example lines, seed validity (at least 300 foods, unique ids and names), and a coverage fixture of invented food texts with the expected food: at least 85 percent of those with a food match it and none matches a wrong food.
- Specs and Web.Tests: a recipe read names foods, and the contract carries `knownFood`.
- Integration (needs Docker): the seed loads once and a rerun changes nothing; the app role cannot write the tables; "scallions" finds a recipe saved with "green onions"; a recipe whose food columns are cleared and whose stored hash is stale is found again after the migrator runs.
- Acceptance: a member searches "scallions" and finds the recipe with green onions.

Added later: each food has a scale mode in the seed, see [0129](0129-scale-modes-discrete-and-sublinear.md).

Added later: the file moved to `src/KungFood.Domain/Data/`, see [0154](0154-reference-data-in-one-folder.md).
