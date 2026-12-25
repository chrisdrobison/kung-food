# 0185: The photo an import was read from is shown while it is checked

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 580, following slice 12 of [the design upgrade](../plans/12-design-upgrade.md). A member checking an import that AI read from a photo was asked to compare it with a photo the screen did not show. It changes [0031](0031-reading-scans-and-photos-with-a-model.md) (point 15, no preview) and [0184](0184-check-an-import-with-its-photo-and-source.md) (what a scan's source shows) in part.

## Decision

1. **The picture served is the one the model was sent**: upright, sRGB, no metadata, at most 2,000 px on its longest side, never enlarged, a JPEG at quality 85. The original bytes are never served.
2. **It is made on each request and not stored.** There is no migration, and imports drafted before this have it too.
3. **Only while the import is drafted and was read from pictures.** A photo has one, a Word file of pictures has each picture the model was sent, a scanned PDF has none. `GET .../imports/{id}` gives their number as `sourcePictures`, counted when read.
4. **Caching as for the page's photo** ([0034](0034-the-photo-of-an-imported-recipe.md)): private for a year, immutable, no sniffing. An import's file never changes.
5. **On the screen** the source is "Your photo" or "Your photos", zoomed to 2 and 4 times inside its own frame, never taller than 70% of the window, and fetched one after another. A longer picture is shown at full width and scrolls in its frame.

## Why

1. The member checks against exactly what was read.
2. A copy made on request needs no column, no storage quota and no cleanup.

## Costs accepted

1. A decode of the photo for each first view, with no limit on how many run at once. Only the household's members can ask.
2. A copy stays in the member's browser cache for up to a year, as with the recipe photo preview.
3. A sideways photo with no orientation recorded stays sideways.
4. A scanned PDF is only a name.

## Not chosen

1. **Serving the original.** It carries the location and other metadata, may be HEIC, and can be large.
2. **Storing a rendered copy.** It needs a column, storage quota and cleanup, and would not cover drafts that already exist.
3. **Rendering PDF pages.** See [0031](0031-reading-scans-and-photos-with-a-model.md), point 2.
4. **Opening the photo in a new tab.** It hides the recipe.
