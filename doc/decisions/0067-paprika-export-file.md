# 0067: A Paprika export file is read by code, field by field, and each chosen recipe is an import of its own

Date: 2026-12-13. Status: accepted. Built by issue 283. Number 0067 was the next free one when this was written; another branch may also take it. Builds on [ADR 0030](0030-importing-an-uploaded-file.md) (an uploaded file), [ADR 0032](0032-several-recipes-in-one-document.md) (a file with several recipes), [ADR 0034](0034-the-photo-of-an-imported-recipe.md) (the photo) and [ADR 0043](0043-bringing-an-archive-back-in.md) (zip limits).

## Context

[Plan 03](../plans/03-import.md) lists Paprika as a Phase 1 source. No real export was available. The format below is what two open-source importers (Tandoor, Mealie) read, as the issue records it, and has not been checked against a real file. A `.paprikarecipes` file is a zip; each entry is one recipe named `*.paprikarecipe`; each entry is gzip-compressed UTF-8 JSON (plain JSON is accepted too). The fields are `name`, `ingredients` and `directions` (text), `notes`, `description`, `servings`, `prep_time`, `cook_time`, `total_time`, `source`, `source_url`, `categories` (a list), `nutritional_info`, `created`, `image_url` and `photo_data` (base64).

## Decision

1. **No model.** The fields are already structured, as JSON-LD is. A Paprika recipe is turned into an `ExtractedRecipe` by a pure function in the domain (`PaprikaRecipes.ToExtracted`) and then goes through `ImportDraft.From`, the same code every other source uses: the ingredient line parser, food matching, yield, times and tag suggestion. `DraftImport` skips `ImportModelFallback` for it, so a Paprika import never asks a model, whatever the draft's completeness. There is no second ingredient parser.
2. **The reader is in `KungFood.DataSources.Documents`, behind a new port `IPaprikaRecipes` in `KungFood.Repositories`.** It is another uploaded file read in process, it needs only `System.IO.Compression`, and the library is already registered in every host, so no new project, package or `AddKungFood...` call is needed. Its tests are in `KungFood.Documents.Tests` (`Test-Documents`). The port takes the bytes and gives either a failure or the recipes found and the entries that were not recipes, and never throws. The mapping from fields to a draft is not in the reader: it is a domain rule.
3. **Recognised by content.** `ImportFileTypes.Detect` calls a file Paprika when it is a zip with at most 1,000 entries (counted from the end record before it is listed, as for Word), at least one entry whose name ends in `.paprikarecipe` (any case), and no `word/document.xml`. The file name and the declared type are never used; the web app's `.paprikarecipes` filter is a convenience. A single bare `.paprikarecipe` file (not in a zip) is not recognised. (Changed by the addendum below.)
4. **The flow is the several-recipes flow.** `StartFileImport` keeps the zip as the snapshot (kind `File`, content type `application/x-paprikarecipes`). `FetchImport` reads it once through the port: a file with exactly one recipe and no unreadable entry goes straight to a draft, as one-recipe documents do; any other readable file is `NeedsChoice`. `GetImport` lists what was found (title, ingredient and step counts, first three ingredient lines) and the entries that could not be read, computed from the stored file each time, as ADR 0032 does for text. `ChooseRecipes` makes a child import per choice whose snapshot is that one recipe as JSON (`application/json`, the photo kept inside it as base64), so deleting or discarding one never touches another. "Import it all as one recipe" does not apply and is refused as `import-choice-invalid`. The `found` list is not cut at 50 (that limit is for text a heuristic split); the limit for a Paprika file is 500 recipes.
5. **Limits.** All sizes are bytes actually read, never sizes the zip declares.
   - File: 50 MB (`PaprikaRules.FileMaxBytes`; our choice: a library with photos is far over the 10 MB of other files, and the archive restore takes 100 MB). Other kinds stay at 10 MB. The edge refuses a declared body over 50 MB plus framing before reading it; the handler then applies 10 MB to every kind but Paprika.
   - Recipes: 500 per file (our choice, so the list stays usable); more is `TooManyRecipes`, whose sentence now names both limits (50 in a document, 500 in a Paprika file).
   - Per entry: 20 MB out of the zip entry and 20 MB out of the gzip (the archive's `EntryMaxBytes`); a gzip that expands over 200 times its size once past 1 MB is refused (the archive's ratio guard); 256 MB expanded in all (the archive's `TotalMaxBytes`). Over any of these the whole file is refused as `TooLong`: nothing else can be trusted from such a file.
   - JSON depth 16, as the archive manifest. Photo: at most 15 MB decoded (`RecipePhotoRules.MaxBytes`).
6. **What maps to what.**

   | Paprika | Draft |
   |---|---|
   | `name` | title (required) |
   | `ingredients` | one ingredient line per non-blank line, through the usual line parser |
   | `directions` | one step per blank-line-separated paragraph (line breaks inside one become spaces); a text with no blank line is one step per line |
   | `description`, then `notes` | notes, one per paragraph |
   | `source` | the draft's author, and a note "Source: ..." (a recipe has no author field) |
   | `source_url` | the import snapshot's address when it is an absolute http or https address, so the recipe's provenance links to it and the duplicate check sees it; else dropped |
   | `servings` | yield, as written |
   | `prep_time`, `cook_time`, `total_time` | times, when text such as "45 min", "1 hr 30 min" or "1:30" reads as one; else dropped |
   | `categories` | suggested tags (`RecipeTags.Suggest`: cleaned, at most 10, at most 40 characters), kept or removed at review |
   | `nutritional_info` | a note "Nutrition: ..." (the recipe has no nutrition fields) |
   | `photo_data` | the draft's photo: decoded, then through the same image pipeline as an uploaded photo (`ReadFactsAsync`, a WebP preview, the original kept); saving makes the recipe's photo as for any import. No minimum size (it is the recipe's own picture) |
   | `rating`, `created` | dropped: a rating is a cook's opinion and belongs to the cook log, and there is no home for an imported one; `created` says nothing about this recipe |
   | `image_url` | never fetched, never read |

   Ingredient group headings are not recovered: Paprika's text has none we know of, so a heading line is kept as a line and flagged unsure.
7. **A bad entry is reported, the rest go on.** An entry that is not gzip or JSON text, is not a JSON object, or has no `name` is listed on the waiting import with its name and a plain reason. A photo that is not base64 is dropped without a word (the reader cannot tell it from none); one the image pipeline will not take, or over 15 MB, loses the photo only and the import's image state says why. A file with no readable recipe is `NothingReadable`; not a zip at all is refused at the start.
8. **Provenance.** A new method `ExtractedMethod.PaprikaFile` is a file source, so the recipe says "Imported from the file <name>". The review screen says it was read from the fields of the Paprika file, and beside the draft it shows the recipe's own fields as plain text.

## Costs accepted

1. The format is unchecked against a real export; the first real file may show a field of another shape. The reader ignores unknown fields and treats a wrong-typed one as absent so that is survivable.
2. The zip is read (gunzipped) again on every read of the waiting import and on every choice; with no photos kept for the list, that is the JSON of up to 500 recipes.
3. A hostile 50 MB zip is parsed in the web process; the limits bound the work, with no time limit, as ADR 0030 accepts for PDFs.
4. The edge's size check is now 50 MB for every upload to this endpoint, so a 40 MB PDF is read from the network before the handler refuses it.

## Not done

1. A real export was not used. The tests build their files in code from invented recipes.
2. A single `.paprikarecipe` that is not in a zip, and any other Paprika export (the HTML export, meal plans, menus, grocery lists, pantry). The single file was added later: see the addendum.
3. More than one photo per recipe: Paprika may keep extra photos in other fields; only `photo_data` is read.
4. Paprika's own ingredient groups, scaling or nutrition as structured data.
5. Fetching `image_url`, or following `source_url`.
6. A rating or a created date.

## Addendum (issue 296): a lone `.paprikarecipe` file is read

A file that is one gzip-compressed recipe, not in a zip, is now a Paprika file. `ImportFileTypes.Detect` calls it Paprika when it starts with the gzip magic and, gunzipped within the entry limits (20 MB, the 200 times ratio guard), is JSON of at most depth 16 whose root is an object with a non-blank string `name`. The file name and declared type are still never used. Anything else that is gzip, damaged or over a limit is not recognised and is refused at the start as `import-file-invalid`, as any other unreadable upload is.

`PaprikaRecipeReader` reads such a file as an export of one recipe, through the same unpacking, limits, field reading and photo handling, so a lone file has one readable recipe and nothing skipped and goes straight to a draft, as a one-recipe `.paprikarecipes` does. Its snapshot keeps the gzip as given, with the Paprika content type; no handler changed. The web upload control also accepts the `.paprikarecipe` extension, under the 50 MB limit.
