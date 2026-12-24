# 0034: The photo of an imported page is copied once, kept privately and never hot-linked

Date: 2026-12-09. Status: accepted.

## Context

Issue 142. A recipe page names a hero image in its structured data. The draft carries that address as `imageUrl`. Showing it from the page's server would tell the site every time a member looks, would break when the page changes, and would let the site decide what the member sees. [Plan 03](../plans/03-import.md) says to download the hero image at import and never hot-link. [ADR 0020](0020-guarded-page-fetch.md) holds every guard on fetching a member-supplied address, [ADR 0033](0033-recipe-photos.md) made a recipe's one photo, and [ADR 0024](0024-saving-an-import-with-provenance.md) made saving an import claim it first and add the recipe second.

## Decision

1. **Never hot-linked.** No screen uses the draft's `imageUrl` as an image source. A Vitest (`noHotLinking.test.ts`) reads the sources of the web app and fails when any file other than a test or the generated client mentions `imageUrl`.
2. **Copied in the background after the draft exists.** `DraftImport` of an import from a web address whose draft has an `imageUrl` marks the image as fetching and publishes the durable message `FetchImportImage`. Every failure ends as "no picture" with a recorded reason; the draft and the import's state are not touched.
3. **Through the guarded fetcher.** The use case resolves the address against the page's final address (`ImportImageRules.AddressOf`: http or https only, a host, no user-info, at most the URL length limit) and calls `IPageFetcher.FetchImageAsync`. The adapter applies every guard of ADR 0020 (address checked where the socket connects, redirects followed by hand and re-checked, robots.txt, default ports, no cookies or credentials, the same user agent). The body is capped at 15 MB while it is read, after decompression, and one time limit (20 s) covers robots, redirects and body.
4. **Checked before it is kept.** The bytes must pass `ReadFactsAsync`, the format must be one `RecipePhotoRules.IsAcceptedFormat` accepts, and the longest edge must be at least 200 px (a tracking pixel or an icon is not a recipe photo).
5. **Kept on the import as its own blob, with a preview.** The original is stored as a blob, and a WebP preview with a longest edge of 640 beside it. The import's image is none, fetching, kept or failed with a reason (`ImportImageFailure`). `ImportDetail.image` is omitted when there is none.
6. **Review screen.** The preview is served by `GET /api/households/{householdId}/imports/{importId}/image?v=` under the household policy, with `Cache-Control: private, max-age=31536000, immutable` and `X-Content-Type-Options: nosniff`; the original is never served. The draft shows the picture, a "Keep this photo" checkbox (ticked), "Copied from the page" and, while fetching, "Looking for the page's photo". A failure is one quiet line, "The page's photo could not be copied." The reason sentence is on the wire in `failureReason`.
7. **Saving.** `CreateRecipe` has `keepPhoto` (default true). In the transaction that marks the import saved and adds the recipe, the import's image is taken (`TakeImageAsync`, after the status change) and, when it was kept and `keepPhoto` is true, its original blob becomes the recipe's `RecipePhoto` (ownership moves, nothing is copied) and `MakePhotoVariants` is published. The preview blob is removed. When `keepPhoto` is false, or the image is still being fetched or failed, the recipe is saved with no photo and the blobs are removed.
8. **A late fetch stores nothing.** `MarkImageKept` and `MarkImageFailed` are conditional updates that need the import drafted and its image fetching. A fetch that finishes after the import was saved or discarded finds neither, records nothing and removes the blobs it made.
9. **Cleanup.** Discarding an import, deleting an imported recipe whose picture was never taken and saving without the photo take the image and send the durable `RemovePhotoBlobs` for its blobs, so a blob store that refuses is retried. Removing the page snapshot keeps its ADR 0029 behaviour (a failure is logged and the blob left). If the blob store fails midway through a fetch, what was stored is removed and the image ends failed as `Unavailable`; a blob that cannot be removed goes to `RemovePhotoBlobs`. A crash between a stored blob and its record leaves a blob no record names, the same orphan window as ADR 0033, until there is a sweep.
10. **Only for a web address.** An uploaded file, a scan or a photo of a recipe card never becomes the recipe's photo.
11. **Household scope.** The image columns are on the `Imports` row, which has forced row-level security. Every repository method takes the household; specs prove another household cannot read an import's image or have it kept.
12. **Why a private copy is treated like the snapshot.** The page snapshot ([ADR 0022](0022-import-draft.md), [ADR 0024](0024-saving-an-import-with-provenance.md)) is a copy of someone else's page kept privately for the household, with its source address, so the draft can be read again. The page's photo is the same kind of thing: kept privately, tied to the address it came from, shown only to the household that imported it and removed with the import. This ADR takes no legal position; the plan's rule stands that sharing outside the household never includes third-party photos.

## Costs accepted

1. A kept picture is up to 15 MB of blob storage per import until the import is saved or discarded; imports that are neither stay until a later cleanup of old imports.
2. The orphan window of item 9.
3. A page's photo is seen as it was when copied; the page changing later does not change it.

## Not chosen

1. **Hot-linking the page's image.** It leaks the member's reading to the site and breaks.
2. **Fetching the picture inside the import's own fetch.** A slow image would delay the draft; the draft is the member's goal.
3. **Copying the original to a new blob on save.** Moving ownership is one row change and cannot leave two copies.

Added later: see [ADR 0162](0162-an-import-ignores-robots-txt.md). robots.txt is no longer read for a photo either.

Added later: see [ADR 0184](0184-check-an-import-with-its-photo-and-source.md). The checkbox of item 6 is replaced by the editor's photo buttons.
