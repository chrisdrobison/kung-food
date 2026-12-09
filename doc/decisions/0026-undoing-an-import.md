# 0026: Undoing an import removes the recipe and the page and leaves a record

Date: 2026-12-09. Status: superseded by [0029](0029-deleting-a-recipe.md).

## Context

Issue 135, the last promise of [plan 03](../plans/03-import.md): a completed import can be undone, so a member who saved a bad read can take it back and the library is as before. The import saved a recipe with provenance ([ADR 0024](0024-saving-an-import-with-provenance.md)) and kept a snapshot of the page in the blob store ([ADR 0008](0008-s3-emulator-and-blob-keys.md)). The recipe may have been edited since, and each save is a version ([ADR 0017](0017-recipe-versions-as-snapshots.md)).

## Decision

1. **One command, for saved imports only.** `UndoImport(caller, importId, confirmLosingEdits)` in `ImportsHandlers`. An import of another household, or none, is `NoSuchImport` (404). An import that is not `Saved` (queued, fetched, drafted, failed, or already undone) is `ImportNotSaved` (409, `import-not-saved`). Undo is idempotent in effect: a second undo changes nothing and gets that refusal, not an error.
2. **Edited means more than one version.** A recipe whose stored version is above 1 has been saved again since the import, whether by an edit or a restore. Without `confirmLosingEdits` the command refuses with `ImportHasEdits` (409, `import-has-edits`) and the problem carries `edits`, the number of saves after the first. With it, or when the version is 1, the recipe is removed. A confirmation sent for a recipe that was never edited changes nothing.
3. **What is removed.** The recipe with its groups, lines, steps, links and versions, through `IRecipeRepository.RemoveAsync`, one `DELETE` on the recipe row whose foreign keys cascade, inside the household's row-level-security transaction ([ADR 0013](0013-row-level-security.md)). It exists for this use; there is no general delete-recipe endpoint. Then the snapshot blob, through `IBlobStore.RemoveAsync`. Recipes keep no images yet (issue 142); when they do, the same command removes the recipe's image blobs, by the prefix or ids that issue defines, before the snapshot.
4. **The import stays as a record.** `IImportRepository.MarkUndoneAsync` is one conditional update from `Saved` to the new `Undone`: it clears the snapshot columns, the draft and the recipe id, and sets `UndoneAt` and `UndoneBy` (two nullable columns, migration `AddImportUndone`). What stays is who imported which address and when, and who undid it and when. `GET` returns the state `Undone`, the address and `undoneAt`, and no snapshot, draft or recipe. The web import page says what was undone and offers **Import again**, a new import of the same address. `MarkFailedAsync` and the other transitions never touch an undone import.
5. **Order and failure.** The recipe tables and the imports table are written by two repositories in two transactions, so the order decides what a crash leaves, and every state has a rerun that finishes the job:
   - Recipe removed, crash before the import is marked: the import is still `Saved` with a recipe id that points at nothing. Undo again: no recipe is found, the import is marked undone and the blob removed. (This is also the state `CreateRecipe` leaves if it dies between claiming the import and adding the recipe, [ADR 0024](0024-saving-an-import-with-provenance.md) item 4, so one rerun repairs both.)
   - Import marked undone, crash or failure before the blob is removed: the recipe is gone and the import is `Undone`, but the page's bytes stay in the blob store with nothing pointing at them. A failed removal is logged and the answer is still success, because the member's undo did happen and the recipe must not come back. A second undo is refused as not saved, so nothing retries it: the orphan is private to the household, unreachable through the API, and a sweep of unreferenced blobs, when there is one, will remove it. This is the cost accepted.
   - A recipe edited between the check and the removal is removed with the edit; the window is one round trip, and the member had agreed to losing edits or was told the recipe had none.
6. **The web app.** An imported recipe's view shows **Undo import** beside "Imported from"; offline it is disabled with its reason. It opens a confirmation dialog (`ui/AppDialog.vue`, a wrapper of the Nuxt UI modal, with `AppButton`'s new `danger` variant): for a recipe the client knows to be unedited, "This removes the recipe and the saved copy of the page." and the request is sent with no confirmation; for an edited one, the count of edits that will be lost, and a button that says so. Cancel comes first and holds the focus; Escape cancels; focus returns to the action. If the server answers `import-has-edits` to an undo the client thought safe, the dialog switches to the edited wording with the server's count and asks again. On success the recipe goes from the offline copies, the app goes to the recipe list and the list says the import was undone.

## Costs accepted

1. A blob can be orphaned by a crash or a failure at the very end (item 5). It holds a copy of a public page, scoped to one household.
2. The undone import keeps the address and who imported it. That is the record the issue's audit trail needs; it holds no page content.
3. Two repositories, two transactions: a combined unit of work was not added for one use.

## Not chosen

1. **Deleting the import row.** The import page, a shared link to it and the audit trail would turn into "not found".
2. **Keeping the recipe until the blob is gone.** A failed blob store would then block the member's undo, and a recipe that has been undone must not come back.
3. **Marking the import undone first.** The recipe's id would be lost before the recipe was removed, and a crash would leave a recipe nothing points at.
4. **A general delete-recipe endpoint.** Deleting a recipe in general has other rules (its place in plans and lists) that are not decided.
