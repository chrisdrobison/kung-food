# 0029: Any recipe can be deleted, and an import's recipe is one of them

Date: 2026-12-09. Status: accepted. Supersedes [0026](0026-undoing-an-import.md).

## Context

[ADR 0026](0026-undoing-an-import.md) let a member undo a saved import and left deleting a recipe in general undecided. That left two ways to take a recipe away, one only for imports, with its own refusals (`import-not-saved`, `import-has-edits`) and a `confirmLosingEdits` flag the server checked. A recipe written by hand could not be deleted at all. The owner decided on one action: delete a recipe, whatever its origin (issue 152).

## Decision

1. **One command.** `DeleteRecipe(caller, recipeId)` in `RecipesHandlers`, answered 204 by `DELETE /api/households/{householdId}/recipes/{recipeId}` under the same household-member policy as the other recipe writes. A recipe of another household, or none, is `NoSuchRecipe` (404, `no-such-recipe`); deleting twice is a 404 the second time.
2. **The server does not second-guess.** No confirmation flag, no refusal for an edited recipe. The web app asks once, in a dialog that says what is lost: the recipe and its history, the saved copy of the page or the pasted text for an imported recipe, and how many times the recipe was edited. The undo command, `POST .../imports/{importId}/undo`, `ImportNotSaved`, `ImportHasEdits` and their problem types are removed; nothing outside the repository used them.
3. **What is removed.** The recipe with its groups, lines, steps, links and versions, through `IRecipeRepository.RemoveAsync` (one cascading `DELETE` inside the household's row-level-security transaction, [ADR 0013](0013-row-level-security.md)). When the recipe came from an import, the import's snapshot blob goes too and the import stays as a record (ADR 0026, item 4, unchanged except for its name): its state is `RecipeDeleted` (it was `Undone`), with `RecipeDeletedAt` and `RecipeDeletedBy` (they were `UndoneAt` and `UndoneBy`), and no snapshot, draft or recipe id. The migration renames the two columns and rewrites existing `Undone` states.
4. **Order and failure** are those of ADR 0026, item 5, with one change in how the import is found. The import is found by the recipe it was saved as (`IImportRepository.FindByRecipeAsync`, a saved import whose recipe id is the recipe's), not by the recipe's provenance, because the recipe may already be gone. Then: the recipe is removed, the import is marked in one conditional update from saved, and the blob is removed.
   - Recipe removed, crash before the import is marked: the import is still saved and points at nothing. Deleting the same recipe id again finds the import, marks it and removes the blob, and answers 204. (`CreateRecipe` leaves the same state if it dies between claiming the import and adding the recipe, so one rerun repairs both.)
   - Import marked, blob not removed: the failure is logged and the delete still succeeds, because the recipe must not come back. The import no longer points at the recipe, so a rerun is a 404 and nothing retries; the blob is private to the household and unreachable through the API, and a sweep of unreferenced blobs, when there is one, removes it.
   - Two deletes at once: one removes the recipe, only the one that marks the import removes the blob, and the other answers 404 if it removed and marked nothing.
5. **The web app.** **Delete** sits beside History and Edit as a quiet action, so Edit stays the main one, and is disabled with its reason while the recipe shows from the offline copy. The dialog is `ui/AppDialog.vue` with a danger confirm button, Cancel first and focused, Escape cancelling and focus returning to Delete. On success the recipe leaves the offline copies, the app goes to the list and the list says "“<title>” was deleted." once. The import page of an import whose recipe was deleted says so with the date and offers **Import again** for a web address and **Paste again** for pasted text.

## Costs accepted

1. A blob can be orphaned by a failure at the very end (item 4), as in ADR 0026.
2. The import keeps the address and who imported it and who deleted the recipe. That is the record the audit trail needs; it holds no page content.
3. A recipe edited between a member opening the dialog and confirming is deleted with the edit. The dialog said how many edits there were when it opened.
4. Deleting a recipe in general has other rules to decide when plans, lists and cookbooks hold recipes (they do not yet). This decision removes the recipe and nothing that refers to it, because nothing does.

## Not chosen

1. **Keeping undo for imports beside a general delete.** Two actions with the same effect, and an extra state machine on the server for the one.
2. **A server-side confirmation for an edited recipe.** The client already says what is lost; a second check made the API harder to call and changed no outcome a member could not see first.
3. **Deleting the import row.** The import page, a link to it and the audit trail would turn into "not found".
4. **A soft delete with a trash.** Possible later; not asked for, and the import's snapshot would need to be kept for as long.

Added later: see [ADR 0115](0115-an-ingredient-line-links-to-a-recipe.md).
