# 0043: An archive is brought back in by a background restore that adds what the household lacks

Date: 2026-12-10. Status: accepted.

## Context

Issue 190, the second slice of epic 17. The zip that Download everything makes ([ADR 0042](0042-export.md)) can be uploaded on `/account` and its recipes, photos and cookbooks are added to the household. No export change was needed: the `kungFood` object of each recipe file holds everything a recipe has. Out of scope: kept versions, saved import pages, eaters, accounts, merging into or overwriting a recipe, archives from other apps (Paprika, Mealie), and cancelling a restore.

## Decision

1. **A slice `Archives`.** Commands and queries in `KungFood.Application/Archives/` (`StartArchiveRestore`, `RunArchiveRestore`, `GetArchiveRestore`, `ListArchiveRestores`), one `ArchivesHandlers` in `KungFood.Interactors/Archives/`, a port `IArchiveRestoreRepository`, and a Postgres table `ArchiveRestores` (key household and id, row-level security with the `household_isolation` policy, as `Cookbooks`). No model is called, no ingredient text is parsed again and nothing is calculated: a line is rebuilt from its stored `text`, exact quantity, unit, food and note.
2. **Start and run are separate.** `POST /api/households/{h}/archive-restores` (multipart `file`) checks the upload cheaply, keeps it in the blob store (`application/zip`), records a `Queued` restore and answers `202` with its detail and a `Location`. It emits `RunArchiveRestore`, which Wolverine delivers to a handler that does the work, so the member can leave the page and come back. `GET .../archive-restores/{id}` reads one and `GET .../archive-restores` the household's latest ten, newest first (the web app finds the latest on return). Both are scoped to the caller's household; another household's restore reads as `no-such-archive-restore` (404). A restore is `Queued`, `Running`, `Done` or `Failed`. The uploaded zip is deleted from the blob store when the work ends, whether it is done or failed. A `RunArchiveRestore` delivered twice does nothing once the restore has ended, and one delivered again while `Running` carries on (what is already added reads as already here).
3. **The layout read** is ADR 0042's and nothing else: `manifest.json` (required: a JSON object with `formatVersion` 1 and a `counts` object), `cookbooks.json`, `recipes/<name>.jsonld` and `photos/<name>.<ext>`. Every other entry (`README.txt`, `versions/`, a nested path under `recipes/` or `photos/`, a directory) is ignored. A recipe file is read from its `kungFood` object (`formatVersion` 1; a newer one is listed as unreadable with that reason): the title from `name`, times from the ISO durations, tags from `keywords`, the groups, lines and steps and the step links from `kungFood`, provenance from `kungFood.provenance`. Step links follow their line to its new id. A file that is not JSON, not a recipe of this format, or fails the recipe's own rules (a title that is too long, a NUL character, and so on) is **unreadable**: it is listed by name with a plain reason and the rest carry on.
4. **New ids, no overwrite, no merge.** Every restored recipe, group, line and step gets a new id and the recipe starts at version 1 with one kept version; `versions/` is not read. Created and updated times are the restore's. A recipe's provenance is kept (address, method, imported-at, parser version, model, file name) with a new import id, because the saved page is not in the archive.
5. **"Already here"** is decided per household, before anything is added: a recipe in the archive is already here when the household has a recipe with **the same title** (`TextKey.Of`: accents folded, lower case) **and the same content**. Content is a SHA-256 over a canonical JSON of the title, yield, prep, cook and total minutes, notes, tags and the ingredient groups, lines and steps (the lines as stored, the step links by the place of the line they link to). Ids, times, version, provenance and photo are not part of it. Same title with other content is added beside the one already here. A recipe added earlier in the same restore counts, so two identical files in one archive add one. The same archive brought in twice adds nothing the second time. A skipped recipe is counted in `alreadyHere` and changes nothing, but it still joins its cookbook (item 7), using the recipe already here.
6. **Photos** go through the existing path: the restore calls the `AddRecipePhoto` handler for the restored recipe with the photo's bytes, so the image processor checks them, the original is kept, `MakePhotoVariants` makes the AVIF and WebP sizes and the blurhash in the background, and the recipe's photo is `Processing` then `Ready` like any upload. A missing photo, or a file that is not a photo the processor can use, is listed as unreadable and the recipe comes in without one. A skipped recipe's photo is not touched.
7. **Cookbooks** are read from `cookbooks.json`. A cookbook is made by name when the household has none with that name (`TextKey.Of`), and filled in the archive's order. A cookbook the household already has keeps its own order and gets only the recipes it lacks, at its end. A cookbook entry that cannot be read, or that would pass 500 recipes, is listed as unreadable. The summary names the cookbooks made and the ones added to.
8. **Guards**, all on bytes actually read and none trusting what the zip says about itself, each with a test:

   | Guard | Value | Where it is refused |
   |---|---|---|
   | Upload size | 100 MiB (`ArchiveRules.UploadMaxBytes`; the request filter allows 64 KiB more for the multipart framing) | on upload, `413` `archive-too-large` |
   | Entries | 10,000 (`EntryCountMax`) | on upload, `400` |
   | One entry uncompressed | 20 MiB (`EntryMaxBytes`) | on upload by its declared size, and again by bytes read |
   | All entries uncompressed | 256 MiB (`TotalMaxBytes`) | on upload by declared sizes, and again by bytes read |
   | Compression ratio | 200 times, counted only once an entry passes 1 MiB (`CompressionRatioMax`, `RatioFloorBytes`) | by bytes read, in the restore |
   | Entry names | at most 260 characters; no absolute path, drive, backslash, `..` segment or control character; no two entries of the layout with one name | on upload, `400` |
   | Manifest | present, a JSON object, `formatVersion` 1, `counts` an object | on upload, `400` |
   | File name | the upload's last path segment, cut to 200 characters | kept as the restore's `fileName` |

   A zip's declared sizes can lie, so the restore reads every readable entry once, counting the bytes it really gets, **before it adds anything**. An archive that fails there ends `Failed` (`TooCompressed`, `EntryTooLarge` or `TooMuchData`) with nothing added. Only then does it read the entries again to add them. Nothing is extracted to disk and no entry name is ever used as a path. The upload is read with asynchronous calls only (`ZipArchive.CreateAsync`, `ReadAsync`), as Kestrel refuses synchronous reads of a request body.
9. **Problems.** `archive-invalid` (400: empty, not a zip, not a Kung Food archive, too many entries, an entry or the whole too large, an unsafe or duplicate entry name; the detail says which in a plain sentence), `archive-too-large` (413), `no-such-archive-restore` (404). A restore that fails in the background carries a `failure.code` (`ArchiveRestoreFailureCode`) and a message, and the status endpoint answers `200` with state `Failed`.
10. **The summary** of a `Done` restore: `added`, `alreadyHere`, `photosAdded`, `unreadable` (file and reason), `cookbooksMade` and `cookbooksFilled`. Progress is `recipesTotal` and `recipesDone` (recipe files looked at). It is kept with the restore, so it reads the same after the member returns.
11. **The web app.** In **Your data** on `/account`, under Download everything, a **Bring in an archive** control: a file field for a `.zip` (refused before upload when it is not one, is empty, or over 100 MB) and a **Bring in** button. While the restore runs there is a status line with progress and a note that the member may leave; the page reads the latest restore on return and every 1.5 seconds while it runs; the summary or the refusal stays on screen. Offline the field and button are disabled with "Bringing in an archive needs a connection." Hooks: `data-bring-in-archive` (the file field), `data-bring-in-archive-start`, `data-archive-progress`, `data-archive-summary`.
12. **Tests.** Specs: a household exported, brought into a second household and exported again, each recipe's JSON-LD equal apart from ids, dates, the photo path, the recipe id, the version and the import id; twice adds nothing; same title with other content is added; a skipped recipe joins its cookbook; an existing cookbook gets only the missing recipes; one unreadable file is named and the rest come in; the photo becomes `Ready`; the upload is deleted; another household sees nothing; and every guard. Web.Tests: the real controller (202, 400, 413, 404, 401, the body-limit filter, reads that are asynchronous only, the same archive twice) and the OpenAPI document. Integration (row-level security of the new table and a round trip over the API in real Postgres and the blob store) and Acceptance (a download brought back in a browser) are written and compiled.

## Costs accepted

1. The upload is held whole in memory while it is checked and again while it is restored (at most 100 MiB, so a larger household's archive is refused). `ZipArchive` over a non-seekable stream would need a temporary file; the cap is the price of not writing one.
2. A restore cannot be cancelled. A crash mid-restore leaves the recipes already added; running it again adds only the rest (item 2).
3. A compression bomb is only seen by reading it, so it is accepted on upload and ends `Failed` in the background (item 8). It costs at most 256 MiB of reading before it is stopped.
4. A restored recipe loses its kept versions and its provenance import id, and its times are the restore's.
5. Two recipes with one title and different content both stay; there is no prompt to choose. Bringing in an archive after editing a recipe here adds the original beside the edited one.
6. `RecipeRepository.AddAsync` now clears the change tracker when a save fails, so one failed recipe does not poison the saves after it in the same restore.

## Left for later

Kept versions, saved import pages, other apps' archives, cancelling, an archive larger than 100 MiB (a streamed read), and a prompt to choose what to do with a recipe whose title is here with other content.

## Not chosen

1. **Overwriting or merging a recipe that matches by title.** It destroys a member's edits and needs a version story; adding beside it loses nothing.
2. **Matching by the recipe's old id.** An archive from another household, or one whose recipe was deleted and made again, would never match, and an old id would have to be trusted.
3. **Doing the work in the request.** A large archive would hold a request open for minutes and fail with the page.
4. **Checking only the sizes the zip declares.** They are written by the sender.
5. **Re-parsing the ingredient text.** The archive holds the stored quantities exactly; parsing again could change them and would call a model for lines the parser is unsure of.

Addendum: the cook log is in the archive and restored by [ADR 0069](0069-cook-log-in-the-archive.md).

Addendum: the sections of a cookbook are restored as [ADR 0101](0101-sections-in-a-cookbook.md) says.
