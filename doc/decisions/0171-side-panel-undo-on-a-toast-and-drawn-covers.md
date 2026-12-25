# 0171: A side panel, Undo on a toast and drawn covers

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 547, the second slice of [the design upgrade](../plans/12-design-upgrade.md). Every later screen stands on a panel, on Undo and on a picture for a recipe without one.

## Decision

1. **One panel wrapper, `AppSidePanel`.** Under 1024 px it is a sheet from the bottom, at most 90% of the height. From 1024 px it is at the right edge, 440 px wide, over a dimmed page. It has a title, and can have a line under it, actions beside Close and a foot that stays in view.
2. **A panel can stand beside the page.** From 1280 px it is 352 px wide, the page makes room for it, nothing is dimmed and a press on the page does not close it. Filter and Activity are beside. Whether it is modal is fixed when it opens.
3. **Focus goes back to what opened it**, unless the member has moved it to the page beside.
4. **The panel publishes its width** as a property of the root element. The shell reads the room it asks for, and a desktop's toasts stand left of it.
5. **`offerUndo(words, undo)`** is a toast with Undo for 8 seconds. There is one at a time in the app. Undo runs once, then says "Undone.", or why it failed. It goes when the household changes or the device's data is cleared.
6. **A food removed from the pantry can be put back**, with its state, amount and use-by date, through the calls the API already has.
7. **A recipe with no photo has a drawn cover.** The first word of the title that names a drawing picks it; a title that names none gets a plate or a pot, chosen by a hash of the title. The colours are the same in both themes.

## Why

1. Looking something up should leave the page in view, and a phone has no room for two columns.
2. Reka remounts a dialog's content when `modal` changes, which would lose what was typed, so a window that changes width keeps the mode it opened in.
3. A question before every removal slows the common case to guard a rare one.
4. A grey box says only that something is missing. A title already says what the dish is, and needs no model, no request and nothing stored.

## Costs accepted

1. A panel opened beside the page and then narrowed below 1280 px lies over the page with no dimming, and a press outside does not close it. One opened narrow stays over the page when widened.
2. A panel beside the page comes after it in the Tab order, however near it stands.
3. Undo does not check what happened since, and the food comes back with a new id.
4. A removal undone in two calls can fail between them: the food is back without its amount or date, and a toast says why.
5. A title can name the wrong thing: "Fish sauce noodles" gets a fish.

## Not built

The layout of any screen, a cover on the recipe page, in its editor, on a cookbook or on the public page, and Undo in place of the questions the app asks today. Each is a later slice of [plan 12](../plans/12-design-upgrade.md).

Added later: the drawn covers are on the public page too, from one data file, see [0189](0189-the-public-page-in-the-apps-look.md).
