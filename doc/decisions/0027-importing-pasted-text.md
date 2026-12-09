# 0027: Pasted text is an import whose snapshot is the text, read by a deterministic reader

Date: 2026-12-09. Status: accepted.

## Context

Issue 136, the "pasted text" source of [plan 03](../plans/03-import.md). A member pastes a recipe and it goes through the same import, review and save as a web page. It must work with no model configured, and nothing the member pasted may be lost ([hard rule 3](../../CLAUDE.md#hard-rules): AI proposes, people approve).

## Decision

1. **One pipeline.** An `Import` has a source kind (`ImportSourceKind`: `Url` or `Text`; the column `SourceKind` defaults to `Url`, so existing rows are unchanged) and a nullable `SourceUrl`. `StartImport` takes `Url` or `Text`. For text it validates, stores the text as the household's blob (`text/plain; charset=utf-8`), records the import already `Fetched` with a `PageSnapshot` (SHA-256, size, time, charset `utf-8`, no final URL) and cascades `DraftImport`. There is no fetch and no new status. `DraftImport` reads the blob and picks the reader by kind. Migration `AddImportSourceKind`.
2. **Limits.** The text must not be blank once trimmed and at most 100,000 characters (`ImportRules.TextMaxLength`), counted after line endings are made `\n`; otherwise `import-text-invalid` (400). It is stored as pasted apart from that. The model sees at most 24,000 characters of it (`ReadableText.Cut`, the same cut as a page's text).
3. **API.** `POST .../imports` takes `url` or `text`. Both is `import-source-ambiguous` (400). Neither stays `import-url-invalid`, as before, so no existing client sees a changed answer. A second endpoint was not needed. `ImportDetail` gains `kind` and `text`; `url` and the snapshot's `finalUrl` become nullable. `text` is returned only while the import is drafted, read from the blob, because the review screen needs it; it is never returned for a saved or undone import.
4. **The reader.** `PastedTextReader.Read` (domain, pure, never throws) returns an `ExtractedRecipe` with the new method `PastedText`. The title is the first non-empty line before any heading (markdown `#`, bold marks and trailing colons trimmed). A heading is a whole line that is only one of: Ingredients, Ingredient list, What you need, You will need (ingredients); Method, Instructions, Directions, Steps, Preparation, How to make it (method); Notes, Tips (notes), in any case, with optional colon, `#` or `**`. Lines under ingredients lose a leading bullet (`-`, `*`, `•`); a markdown sub-heading, a line ending in a colon, or "For the ...", starts a named group. Lines under the method lose a leading bullet and step number (`1.`, `1)`, `Step 1:`, a bare `Step 1`; `1.5 cups` is not a number); when blank lines separate the steps, or any line is numbered, an unnumbered line directly after a step continues it (joined with one space), else each line is a step. Lines between the title and the first heading become the description. Nothing is reworded, reordered or invented and no quantity is computed; the ingredient lines then go through `ImportDraft.From` and the Kitchen parser like any other.
5. **Text the reader cannot split** (neither an ingredients nor a method heading) is not an error. The draft carries `unsplit: true`: the title is the first line when there is a second line and the first is at most 200 characters, and the rest is one step, so the whole text is in the draft and the member sorts it by hand. A single line has no title and is the block; a block over 5,000 characters is refused by the save until the member cuts it, which is what sorting by hand means. Rejected: an empty draft with the text only beside it (the member would retype), and failing the import (nothing to review). The review screen says so plainly and shows the pasted text beside the editor. This works with `Models:Provider=None`.
6. **Model fallback reuses the gap-filling job.** The reader's result goes to `ImportModelFallback` unchanged, with the pasted text as the readable text, so the same prompt, the found-in-the-text check, the AI marks and the save confirmation apply. Unsplit text counts as lacking ingredients and steps; a model that supplies steps replaces the block and clears `unsplit`. The method stays `PastedText`, never `PageText`.
7. **Provenance.** `RecipeProvenance.SourceUrl` is nullable; for pasted text it is null and the method is `PastedText`. The source kind is derived from the method (`RecipeProvenance.Kind`) and returned as `kind` on the wire rather than stored again, so the two cannot disagree. The `Recipes` row is read as provenance when `ProvenanceImportId` is set, not `ProvenanceSourceUrl`. The recipe view says "Imported from pasted text", with no link.
8. **Web.** `/recipes/import` offers "Web address" or "Pasted text" (`AppSegmentedControl`, `AppTextarea`; `?source=text` preselects the second). The source panel shows the pasted text as plain text with its line breaks, scrollable and focusable, never as HTML. Line originals read "As pasted".
9. **Undo.** The existing undo works unchanged: it removes the recipe and the stored text and leaves the import undone. The UI says "the pasted text" instead of "the saved copy of the page" and offers "Paste again" instead of "Import again" (the text is gone with the snapshot). It was replaced by a general delete of a recipe ([ADR 0029](0029-deleting-a-recipe.md)), which the pasted-text import uses unchanged.

## Costs accepted

1. A pasted recipe with no headings arrives as one step, and one over 5,000 characters cannot be saved until it is cut.
2. A recipe whose headings are in another language, or whose ingredients are not under a heading, is unsplit or mis-split; the member reviews every draft.
3. Intro text between the title and the first heading is kept as the description, which the draft does not carry; it stays visible in the pasted text beside the editor.
4. The text is kept in the blob store like a page, so it is household-private and removed when its recipe is deleted; a failed removal can orphan it, as in [ADR 0026](0026-undoing-an-import.md).

## Not chosen

1. **A separate endpoint and status machine.** The pipeline after the fetch is identical.
2. **Always sending text to a model.** The deterministic reader must work alone, and a model is only for gaps.
3. **Storing the text on the import row.** It can be 100,000 characters and the blob store already holds snapshots.
