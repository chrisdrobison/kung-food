# 0180: The recipe page is the editor, with Undo for every change

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 565, the eleventh slice of [the design upgrade](../plans/12-design-upgrade.md). The editor was a form that did not look like the recipe it made: a field and a menu for every line, six boxes of facts, and Undo only for the last paste. It replaces point 7 of [0086](0086-ingredients-first-and-one-line-editor.md).

## Decision

1. **The editor looks like the recipe page.** The title, Makes, Prep, Cook, Total and the tags are fields in place; ingredients, steps and notes are rows that read as the recipe does. An amount reads as it was written, never converted or rounded, unlike on the recipe page.
2. **One row is open at a time**, with its field, what was read from it, move up and down, remove, and Done. Done and Escape close it, and a row left blank goes.
3. **Undo takes back every change**, one at a time, the photo too. Typing in one field is one change until the field is left, and typing back what was there is none. The bar counts the changes; Save and loading the latest version clear them; nothing survives a reload. While a save runs the page takes no changes, so none can be lost.
4. **No blank rows wait at the end.** "Add an ingredient", "Add a step" and Enter make one; "Add a heading" and "Put a heading above" name a group, and removing a heading moves its rows up. A new heading left without a name is no change and is not saved.
5. **Lines to check are marked in place** with what the page, text or file said and "Looks right". Changing the line clears it too, and the count at the top goes to the first one.
6. **Makes and the times are written as text** ("6 to 8 servings", "1 hr 15 min"). A field nobody touched sends back what was stored.
7. **A step says what cook mode will show**: the linked ingredients, with a way to add one without typing `@`, and the timers found.

Web only: no API, domain or database change.

## Why

1. A member sees what the recipe will look like while writing it.
2. Undo for everything makes every control safe to try, so nothing needs to ask first.
3. A row at rest is short, so a long recipe is read and moved without passing boxes.

## Differs from the drawings on purpose

1. "Take a photo" stays beside the photo button on a phone.
2. An open line keeps "Change the parts" and its "…" menu, which the drawings leave out.
3. The photo beside a recipe read from a photo is not drawn here.

## Costs accepted

1. Changing a line takes a press to open it first.
2. Undo history holds a copy of the draft for each change.
3. A change taken back cannot be done again.

## Not built

Redo; finding ingredients in a step without being asked; the original photo with the line marked on it (the API does not give the file); the rest of the import screen (a later slice).

## Not chosen

1. **The browser's own undo.** It covers one field, not a move, a removal or a photo.
2. **A separate reading preview.** It would be a second page to keep like the first.
3. **Every row always a field.** It reads as a form again.
