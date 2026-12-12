# Imports

Turning a web address, pasted text or an uploaded file into a draft a member reviews. Decisions: fetch [ADR 0020](../../../doc/decisions/0020-guarded-page-fetch.md), page reader [ADR 0021](../../../doc/decisions/0021-recipe-page-reader.md), draft [ADR 0022](../../../doc/decisions/0022-import-draft.md), model gaps [ADR 0025](../../../doc/decisions/0025-model-fallback-for-imports.md), text [ADR 0027](../../../doc/decisions/0027-importing-pasted-text.md), duplicates [ADR 0028](../../../doc/decisions/0028-duplicate-imports.md), files [ADR 0030](../../../doc/decisions/0030-importing-an-uploaded-file.md), scans [ADR 0031](../../../doc/decisions/0031-reading-scans-and-photos-with-a-model.md), several recipes [ADR 0032](../../../doc/decisions/0032-several-recipes-in-one-document.md), photo [ADR 0034](../../../doc/decisions/0034-the-photo-of-an-imported-recipe.md).

## Rules

1. The chain is `StartImport` or `StartFileImport`, then `FetchImport`, `DraftImport` and, for a page with a picture, `FetchImportImage`, each cascaded by the one before. Pasted text is recorded `Fetched` and skips the fetch. Each step checks the import's state, so a second delivery is harmless; `DraftImport` on a drafted import replaces the draft and asks the model again.
2. A race is settled by a conditional update in `IImportRepository` (`MarkSavedAsync`, `MarkDiscardedAsync`, `MarkNeedsChoiceAsync`, `MarkImageKeptAsync`, `MarkImageFailedAsync`, `MarkRecipeDeletedAsync`). A picture fetched too late stores nothing and removes its blobs.
3. The snapshot's bytes live in `IBlobStore` under the household. The import keeps the blob id and the facts (the charset too). The API serves no snapshot address: `GetImport` returns pasted or file text while the import is drafted, and `GetImportImage` the picture's preview.
4. `DraftImport` works in this order: decode (`PageText`: byte-order mark, the site's charset, a meta declaration in the first kilobyte, UTF-8); read by code (`IRecipePageReader`, `PastedTextReader`, or `ImportScanReading` for pictures); `ImportDraft.From` (pure; a line the parser cannot read is kept as written and flagged unsure); model gaps (`ImportModelFallback`, after the reading and never instead of it, each answer checked by `GapFilling` or `LineSuggestions`); duplicates (`DuplicateCheck`, which never fails the import).
5. `CompletenessScore` (`KungFood.Domain.Imports`) says whether a reading is good enough to skip the model. Nothing readable fails the import as `NothingReadable` and keeps the snapshot.
6. The draft is one `jsonb` column written like a version snapshot ([ADR 0017](../../../doc/decisions/0017-recipe-versions-as-snapshots.md)): exact quantities as decimal strings, members added later read as absent.
7. Saving a draft is `CreateRecipe` with an `importId`, in [Recipes](../Recipes/README.md).
8. `ListImports` is `IImportRepository.ListOpenAsync`: not saved, discarded or recipe-deleted, newest first, 50.

## Where things are

`ImportsController`; `Imports/ImportFileSizeLimitAttribute.cs` in Web refuses an oversized upload before it is read. Refusals at the start: `ImportTextInvalid`, `ImportSourceAmbiguous`, `ImportFileInvalid`, `ImportFileTooLarge`.
