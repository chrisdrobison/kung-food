# Export

A recipe as schema.org JSON-LD, and the household as a streamed zip. Decision: [ADR 0042](../../../doc/decisions/0042-export.md). [Archives](../Archives/README.md) reads the zip back in; change the two together.

## Rules

1. The slice has no port of its own. `ExportHandlers` reads through the existing ports.
2. The mappers (`RecipeJsonLd`, `RecipeVersionJson`, `CookLogJson`, `CookbooksJson`, `ArchiveManifestJson`) are pure: no IO and no quantity arithmetic.
3. `ExportHousehold` carries a writer and hands it the `HouseholdArchive` while the handler runs. The handler's database session ends when it returns, so the archive must be read inside it.
4. `HouseholdArchiveEntries` produces a lazy `IAsyncEnumerable<ArchiveEntry>`, one recipe at a time (its versions and at most one photo in memory), the manifest last. Nothing is buffered whole.
5. `Export/ZipArchiveResponseWriter` in Web is that writer. It writes into a `ZipArchive` over the response body with asynchronous calls only, because Kestrel forbids synchronous IO.

6. A recipe with cook log entries has `cooklog/<name>.json` ([ADR 0069](../../../doc/decisions/0069-cook-log-in-the-archive.md)); the manifest counts them. Change it with `CookLogRestorer` in Archives.

## Where things are

`ExportController` serves `GET /api/households/{h}/recipes/{r}/export` and `GET /api/households/{h}/export`. Web app: `features/export/` (**Download recipe** on the recipe page, **Download everything** in **Your data** on `/account`; plain downloads, disabled offline).
