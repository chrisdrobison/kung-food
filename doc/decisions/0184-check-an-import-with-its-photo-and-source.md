# 0184: An import is checked with its photo and source

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 575, the second half of slice 12 of [the design upgrade](../plans/12-design-upgrade.md). The review screen showed the page's photo behind a "Keep this photo" checkbox and put a summary of the page under the recipe on a phone, so a doubted line could not be compared with what was written. It changes [0034](0034-the-photo-of-an-imported-recipe.md) (point 6, the checkbox) and [0028](0028-duplicate-imports.md) (the notice) and [0036](0036-photo-saved-with-the-recipe.md) (point 6, no photo area) in part. The web app only; the API and what is stored are unchanged.

## Decision

1. **The photo is the recipe's picture**, above the title, with the editor's Change photo and Remove photo. Each change to it counts and can be undone. The waiting area has the photo's size; with no photo there are only buttons.
2. **Saving** sends `keepPhoto` as true for a kept copy the member did not remove, else false, and nothing for an import with none. A photo the member chose is sent after the recipe is made and takes the place of the copy. Once the recipe is made, the import is not read again. A photo still being copied is waited for up to a minute, through a lost connection or a failing server; after that the page says it could not be copied.
3. **The source stands beside the recipe** from 80rem, open, and can be closed. Narrower, a button opens it as a side panel.
4. **A page's source is its ingredients as written**; a text is shown whole. A page with recipe data says what the page didn't say: title, ingredients, instructions, yield and times. Any other source says only that a title, ingredients or instructions were not found. Yield and times the editor could not take are listed, from recipe data or a Paprika file; a Paprika time that cannot be read at all is not listed. Lines still to check are highlighted, matched by their words: of two equal lines with one to check, one is highlighted.
5. **Duplicates are plain lines**: "You already have this page", then "You may already have it", each recipe a link.

## Why

1. The member checks what they will save against what was written, with both in view.
2. The photo is changed as on any recipe, so there is one thing to learn and Undo covers it.
3. Keeping the page's photo underneath a chosen one means a refused upload leaves the recipe as the screen shows it.

## Differs from the drawings on purpose

1. Retry with AI stands beside Show the page.
2. The highlight uses the caution colours of the line's own row, not a brighter yellow.
3. On touch the photo also has Take a photo.
4. Yield and times the editor could not take are under "Also on the page", or "Also in the file" for a file.

## Costs accepted

1. A line the model wrote differently, such as with another apostrophe, is not highlighted in a text.
2. Of two equal lines, the highlighted one may be the one already checked.
3. A time on a page that the app cannot read is listed as not said.
4. A text, a file or a scan is never said to lack a yield or times, though it may.

## Not built

The photo or scan a recipe was read from, shown beside it: the API does not give the file. The steps as written, pressing a highlighted line to go to it, and a linked recipe while checking an import.

## Not chosen

1. **A panel over the page at every width.** A wide screen has room for both.
2. **A second photo component for imports.** The editor's already holds, crops and discards a photo.

Added later: see [ADR 0185](0185-show-the-photo-while-checking-an-import.md). The source of an import read from a photo now shows the photo.
