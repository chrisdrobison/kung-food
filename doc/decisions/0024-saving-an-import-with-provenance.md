# 0024: Saving an import makes a recipe with provenance the import stamps

Date: 2026-12-09. Status: accepted.

## Context

Issue 134, steps 8 and 9 of the import pipeline ([plan 03](../plans/03-import.md)): a member reviews an import's draft and saves it. The recipe must say where it came from and how it was read, and nothing may be saved before the member says so ([hard rule 3](../../CLAUDE.md#hard-rules)).

## Decision

1. **One create endpoint.** `CreateRecipe` (and `POST .../recipes`) takes an optional `importId`. The recipe is made from the parts the member sent, which they reviewed, not from the stored draft. There is no endpoint for "save the draft as it is".
2. **Provenance is stamped from the import.** `RecipeProvenance` is the snapshot's final address, the draft's method, the import's id, the time the page was fetched and `IngredientLineParser.Version`. The request carries none of it; a provenance member in a request body is ignored. The parser version is the Kitchen constant at the moment of saving; it starts at 1 and is raised when the parsing rules change.
3. **Refusals.** An import that is not the household's (or does not exist) is `NoSuchImport` (404, the existing problem). An import with no draft (queued, fetched or failed) is `ImportHasNoDraft` (409). An import already saved is `ImportAlreadySaved` (409). An invalid recipe is refused as before and leaves the import drafted, so the member can fix it and save again.
4. **An import is saved once.** `ImportStatus.Saved` and `Import.RecipeId` record it. `IImportRepository.MarkSavedAsync` is one conditional update from drafted, so two saves racing give one winner; the winner adds the recipe. It claims the import first and adds the recipe second, so an exception between the two leaves a saved import with no recipe; the recipe tables and the imports table share one database but not one repository call, and a later change can fold them together if that gap matters. `DraftImport` and `MarkFailed` never touch a saved import. A saved import keeps its draft and snapshot; `GET` returns the recipe id and no draft.
5. **Where it is kept.** Five nullable columns on `Recipes` (`ProvenanceSourceUrl`, `ProvenanceMethod`, `ProvenanceImportId`, `ProvenanceImportedAt`, `ProvenanceParserVersion`) and a nullable `RecipeId` on `Imports`, in the migration `AddRecipeProvenance`. Row-level security is the tables' existing policies. There is no foreign key from `Imports.RecipeId` to `Recipes`, because a recipe cannot be deleted yet and the composite key would add a second way for the two rows to disagree.
6. **Edits leave it alone.** `ReplaceAsync` never writes the provenance columns; an update and a restore carry the stored value over in the returned recipe. It is not in a version snapshot and not in a diff, so history stays about the recipe's content and a restore cannot give a recipe a source it did not have.
7. **Reading it.** `RecipeDetail.provenance` is null for a recipe written by hand. The recipe view shows "Imported from" the host as a link near the title.
8. **The screen.** The import has a route of its own by id, so a reload or a shared link reopens it, and "try again" on a failed import starts a new import of the same address (no new endpoint). An import screen never works offline.

## Costs accepted

1. The editor has no field for yield, times, notes or image, so the draft's are shown beside it and not saved.
2. The time of the import is the page's fetch time, not the time of saving; the saved recipe's own `createdAt` says when it was saved.
3. A saved import keeps its draft, so the draft's JSON stays a stored format for as long as imports are kept.

## Not chosen

1. **Taking provenance from the client.** A client could claim any source.
2. **Saving the stored draft on the server.** The member's corrections would need a second path, and the draft is replaceable ([ADR 0022](0022-import-draft.md)).
3. **Provenance in version snapshots.** It would make a restore able to change where a recipe says it came from.
