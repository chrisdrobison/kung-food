# 0042: A recipe downloads as schema.org JSON-LD and the household as a streamed zip

Date: 2026-12-09. Status: accepted.

## Context

Issue 188, the first slice of epic 17. No lock-in is a founding rule ([vision](../plans/00-vision-and-scope.md)): everything a household put in can be taken out, in formats other software reads. The recipe page reader ([ADR 0021](0021-recipe-page-reader.md)) already reads schema.org JSON-LD from a page, so what we write is what we read. Out of scope: importing an archive (done in [ADR 0043](0043-bringing-an-archive-back-in.md)), saved import pages, accounts and sign-in methods, eaters and invitations, Cooklang, printable output, scheduled or emailed exports.

## Decision

1. **A slice `Export`.** Queries in `KungFood.Application/Export/` (`ExportRecipe`, `ExportHousehold`, with `RecipeFile`, `HouseholdArchive` and `ArchiveEntry`), one `ExportHandlers` in `KungFood.Interactors/Export/`. No new port: recipes, versions, photos, cookbooks, accounts, households and the blob store all read what is needed today. No model is called and nothing is rounded or calculated; quantities are written as the exact fractions they are stored as. Both queries are scoped to the caller's household, and another household's recipe reads as `no-such-recipe`.
2. **The mapper is pure.** `RecipeJsonLd`, `RecipeVersionJson`, `CookbooksJson` and `ArchiveManifestJson` take domain values and return bytes. They do no IO and read no clock, so the same recipe gives the same bytes. Every JSON file is UTF-8 without a byte order mark, indented by two spaces, with LF line ends and one final newline. Property order is the order below. A property with no value is left out (never `null`). System.Text.Json's encoder keeps letters as themselves and escapes `<`, `>`, `&` and `'` (as `<` and so on), so a file pasted into a page cannot close its script. Instants are UTC, `yyyy-MM-ddTHH:mm:ss[.fffffff]Z` with trailing zero fractions dropped.
3. **The recipe file** (`GET /api/households/{h}/recipes/{r}/export`, `application/ld+json`, `Content-Disposition: attachment; filename="<slug>.jsonld"`). A schema.org `Recipe`:

   | Property | Value |
   |---|---|
   | `@context` | `"https://schema.org"` |
   | `@type` | `"Recipe"` |
   | `name` | the title |
   | `url`, `isBasedOn` | the source address, only for a recipe imported from a web page |
   | `datePublished`, `dateModified` | created and updated instants |
   | `recipeYield` | the stored yield as words a member would write: amount, `to` and the high end for a range, then the unit (`6 to 8 servings`, `1 1/2 cups`, `4`); only the whole and the remainder of a fraction are split. Omitted without an amount or unit |
   | `prepTime`, `cookTime`, `totalTime` | ISO 8601 durations of the stored minutes (`PT15M`, `PT1H30M`, `PT2H`); omitted when unknown. The total is the stored total, never prep plus cook |
   | `keywords` | the tags in order joined with `, ` |
   | `image` | only in the archive: the photo's path relative to the file (`../photos/<name>.jpg`). Never in the single download, because photos are private to the household |
   | `recipeIngredient` | every ingredient line's original text exactly as stored, groups flattened in order. Group names are not invented into the lines |
   | `recipeInstructions` | `HowToStep` items (`text`); a step group with a name is a `HowToSection` (`name`, `itemListElement`), a group with no name contributes its steps directly. Empty groups are left out |
   | `kungFood` | the extension below |

   **The `kungFood` object**, plain JSON, in this order: `formatVersion` (1); `recipeId`; `version` (the recipe's version number); `yield` (`amount`, `amountTo`, `unit`, the amounts as fractions); `notes` (strings); `ingredientGroups` (`id`, `name`, `lines`: `id`, `text`, `quantity`, `quantityTo`, `unit` (a Kitchen unit code), `food`, `note`); `stepGroups` (`id`, `name`, `steps`: `id`, `text`, `links`: `lineId`, `start`, `length`, counted in UTF-16 code units of the step's text); `provenance` for an imported recipe (`sourceUrl`, `kind` (`Url`, `Text` or `File`), `method`, `importId`, `importedAt`, `parserVersion`, `aiModel`, `fileName`). A **fraction** is `{"numerator": n, "denominator": d}`, integers in lowest terms with `d` above 0; `quantity` is the amount or the low end of a range and `quantityTo` the high end. A line with no quantity has neither.

   **The file name** is a slug of the title: `TextKey.Of` (accents folded, lower case), every run of anything other than an ASCII letter or digit made one hyphen, none at either end, at most 60 characters, `recipe` when nothing is left, then `.jsonld`. A recipe that is not there reads as a 404 problem (`no-such-recipe`), as does another household's.
4. **The archive** (`GET /api/households/{h}/export`, `application/zip`, `Content-Disposition: attachment; filename="kung-food-<yyyy-MM-dd>.zip"`, the date UTC). Paths use `/`, have no leading slash and are unique. For each recipe `<name>` is `<slug>-<first 8 hex digits of its id>`; because a version 7 id starts with a timestamp, two recipes made within about a minute can share their first 8 digits, so when a name is taken the id part grows by two digits at a time until it is free (at most the whole id). Entries come in this order:

   | Path | Holds |
   |---|---|
   | `README.txt` | what the archive is and its layout, in plain words |
   | `recipes/<name>.jsonld` | the recipe file of item 3, with `image` when the archive holds its photo. Recipes are in title order |
   | `versions/<name>/<n>.json` | every kept version of that recipe, oldest first: `formatVersion`, `version`, `savedAt`, `savedBy` (the account's display name, left out when the account is gone), `recipe` (`title`, `prepMinutes`, `cookMinutes`, `totalMinutes`, `tags`, then `yield`, `notes`, `ingredientGroups` and `stepGroups` as in the `kungFood` object). A version never holds the photo, as it never does in the app |
   | `photos/<name>.<ext>` | the recipe's photo (item 5) |
   | `cookbooks.json` | `formatVersion`, `cookbooks`: by name, each `id`, `name`, `description` and `recipes` in the cookbook's order, each `id`, `title` and `path` (the recipe's file in the archive) |
   | `manifest.json` | written last: `formatVersion` (1), `exportedAt`, `household` (its name), `counts`: `recipes`, `versions`, `photos`, `photosSkipped`, `cookbooks`, each counted as the entries were produced |

   An empty household still has `README.txt`, an empty `cookbooks.json` and a manifest of zeros. Entry times are the recipe's updated time, the version's saved time, the photo's added time, and the time of the export for the others.
5. **Which photo copy.** A photo that is `Ready` is exported from its original when the blob store still has it (the bytes unchanged, the extension from the blob's content type: `jpg`, `png`, `webp`, `avif`, `heic`, `gif`), and otherwise from its largest sized copy (a longer edge first, WebP before AVIF). A photo still processing or failed, or one whose blobs cannot be read, is left out and counted in `photosSkipped`; the recipe is exported without `image`. The photo is read through `IBlobStore.ReadAsync` once the recipe's file is about to be written, so its path is known and the file is never described by a photo it lacks.
6. **Streaming.** The handler reads the household, its recipe list, its photo records and cookbook list only when enumeration starts, and hands the writer that `ExportHousehold` carries a `HouseholdArchive`: the file name and a lazy `IAsyncEnumerable<ArchiveEntry>`. An entry is a path, a last-modified time, whether to compress it and a function that opens its content. `HouseholdArchiveEntries` is an async iterator, so nothing past the entry being written is read: one recipe, its versions and at most one photo are in memory at a time (a photo is at most 15 MB; `IBlobStore.ReadAsync` returns a whole blob, so a photo is held whole while its entry is written, and a stream-returning read is the change if that becomes a problem). `KungFood.Web/Export/ZipArchiveResponse`, the writer the controller passes, writes the entries into a `ZipArchive` created over the response body in create mode, one entry at a time, then disposes each content stream. The zip is never buffered whole. **Synchronous IO is avoided**: Kestrel refuses synchronous writes, so the writer uses the asynchronous APIs of .NET 11 throughout: `ZipArchive.CreateAsync`, `ZipArchiveEntry.OpenAsync`, `Stream.CopyToAsync` and `DisposeAsync` (which writes the central directory). The response stream cannot seek, so the zip uses data descriptors; photos are stored (not compressed), the rest deflated. The request's cancellation token is passed to every read and write, so a cancelled download stops reading. The enumeration uses the handler's repositories, whose database session ends when the handler returns (returning the lazy archive to the controller failed against Postgres with a disposed context), so the handler awaits the writer before it returns; a failure after the first byte aborts the response, which a client sees as a failed download.
7. **HTTP.** `ExportController`, the household member policy, 404 problems for an unknown household, recipe or other household's recipe, 401 when signed out. Both answers are `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`. Both are `GET`s, so a link with the `download` attribute is a download and needs no request header.
8. **The web app.** On the recipe page, at the foot (below the panels, not in the crowded header), a quiet **Download recipe** link with one line saying it is a JSON-LD file other recipe apps can read. On `/account`, a **Your data** section between Appearance and Sign out with **Download everything** and two sentences on what the zip holds. Both are plain anchors with `download` to the API path (the session cookie goes with a same-origin navigation), so there is no progress UI. Offline (the recipe shown from the copy kept on the device, the browser reporting no connection, or on the account page its sign-in methods unreachable) the link is a disabled button with "Downloading needs a connection." beside it. Hooks: `data-recipe-download`, `data-download-recipe`, `data-your-data`, `data-download-everything`.
9. **Tests.** Specs: the files of an imported and a hand-written recipe against expected files checked in (`tests/KungFood.Specs/Export/Expected/`), exact fractions, determinism, slugs, scoping, and the archive's entry list, manifest, cookbooks, versions, slug collisions, skipped and fallback photos, laziness and cancellation. Web.Tests: both endpoints through the real controllers (status, type, disposition, a zip that opens), the recipe page reader reading the file back (title, ingredients, sections, yield, times, keywords), 404 and 401, and the OpenAPI document. Integration (Postgres and the blob store) and Acceptance (a download in a browser) are written and compiled. Vitest: both controls and the offline states.

## Costs accepted

1. A photo is held whole in memory while its entry is written (item 6).
2. The archive is read in many small repository calls (a recipe, its saves, each version), so a large household makes many queries over a long request. Fine for a household's few hundred recipes.
3. A recipe changed while the archive is written is exported as it was when its turn came; the archive is not one snapshot and its manifest counts what it wrote.
4. Group names appear only under `kungFood`, so another app reading the file sees one flat ingredient list.
5. The recipe file stops at the household's own data: saved import pages are not in the archive (a recipe says where it came from, and the page can be fetched again).

## Left for later

Importing an archive (built in [ADR 0043](0043-bringing-an-archive-back-in.md) from the files above), Cooklang, a stream-returning blob read, an export of eaters and of the account, and a scheduled export.

## Not chosen

1. **Buffering the zip in memory or a temporary file.** A large household would hold its photos twice.
2. **A background job that makes the archive and mails a link.** A stored copy of everyone's data is a new thing to protect and delete; a download is made on demand and kept nowhere.
3. **Group names invented into the ingredient lines** (`## For the crust`). schema.org readers would show them as ingredients.
4. **A mapper in the web project or in a data source.** It has no IO and is the behaviour under test, so it sits with the use case.

Addendum: the cook log is in the archive and restored by [ADR 0069](0069-cook-log-in-the-archive.md).

Addendum: `cookbooks.json` also carries a cookbook's sections, see [ADR 0101](0101-sections-in-a-cookbook.md).
