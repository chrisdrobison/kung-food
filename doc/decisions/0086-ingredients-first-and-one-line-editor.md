# 0086: The recipe page puts the ingredients first, and the editor is one line for each thing

Date: 2026-12-15. Status: accepted.

## Context

Epic 340, issue 343. After [0085](0085-side-bar-leads-to-cookbooks-and-tags.md) the recipe page still began with a photo banner, a source line, a row of seven buttons and links and several sentences, so the first ingredient was below the first screen on a laptop and under the tab bar on a phone. The cookbook page had a button and a text link for each recipe, and the editor showed every part of every ingredient line.

## Decision

1. **The recipe page header** is a grid of two columns, text on the left and the photo on the right: 4:3 and 15 rem wide from 640 px, an 88 px square below that. From 640 px the photo spans two rows, the title, source and facts are in the first row of the left column and everything under them is in the second, so no gap opens between the facts and the buttons; below 640 px the second row spans both columns. Without a photo the text has the full width. Under the title come, in this order, the source (only for an assistant or a page: a file or pasted text is not named), one line of facts that also says when it was last cooked, a warning for each food an eater must avoid, the buttons, the timer line, the planned day, the cookbooks it is in ("In Weeknights, Baking", only when it is in one) and the tags. A scale that no choice stands for is shown by the servings field; a recipe with no servings field says "Scaled by 1½×" under the choices instead. (Added later: see [0160](0160-one-scale-and-units-row.md): every scaled recipe says its factor.)
2. **The buttons** are Cook (the one filled button, only for a recipe with steps), Plan, Add to shopping, Cooked this and a menu "More for this recipe" with Edit, Cookbooks, History, Download and, last, Delete. A recipe that is shown from the copy on the device says once, "These need a connection: plan, shopping, cooked, download and delete.", and those controls are disabled and name that line.
3. **Ingredients stay in view.** (Added later: the columns share the width 2 to 3 and Method is called Instructions, see [07](../plans/07-ux-design.md#app-shell)) From 900 px of content width the ingredients are a 20 rem column that sticks while the method is read and scrolls by itself when taller than the window; the notes go under the method. Below 900 px they are tabs, and a recipe with no notes has no Notes tab or heading. No ancestor of the sticky column clips or scrolls.
4. **The weight note** ("~ marks an estimate from USDA average weights.") is behind an info button beside Units. (Added later: see [0160](0160-one-scale-and-units-row.md): on the recipe page it is a line under the ingredients.) Cook mode has the same button, drawn inside its night theme.
5. **Cookbooks.** The list is tiles (name and count). A cookbook page has a back link, the name with its number, **Add recipes** (the filled button; an icon below 1024 px) and a menu "More for this cookbook" with Edit name and description, Change order and Delete cookbook. Each recipe card has a menu with **Remove from cookbook**. **Change order** replaces the grid by a plain list with drag handles, the Alt with arrow keys and a filled **Done**; it is not offered with fewer than two recipes, and each move is saved at once as before.
6. **History** is a back link, "History of …" and a ruled list. **Restore this version** is in a menu on each row and asks the same question before it restores.
7. **The editor** has a bar that sticks to the top with the title, Cancel and **Save recipe**, the one filled button; the bar is inside the form, so Save still submits it. Below 640 px the heading is smaller and the button reads "Save" with the name "Save recipe". The photo sits beside the title with **Change photo** and **Remove photo**, one line each and aligned with the photo's edge; on a phone they are beside the photo, under the title. The six short facts are six across only when the row is wide enough for every label on one line (a container query), else three by two. An ingredient is one line: handle, text, menu. The menu has **Show the parts** or **Hide the parts** and **Remove**. The parts open from the start when one has an error and when an imported line is unsure, doubtful or filled in by AI, so these are checked. A line that could not be read says "Saved as typed" and has no parts. A group is one line with its menu **Remove group, keep its lines** (steps: "keep its steps"). A step has a handle, its number, its text and a menu. A note's menu has Move up, Move down and Remove. Ingredients and steps are side by side from 860 px of form width and stacked below.
8. **Menus** run a chosen item after the menu has closed and focus is back on its button (`AppMenu`). A dialog opened from a menu therefore returns focus to the menu button, and an item that removes something can move focus to the next one.
9. **The cook log** on the recipe page is the section "Cooked" with the summary, the latest verdicts and the entries. Each entry has one menu "More for the cook on <date>" with Edit and, last, Delete; after a delete focus moves to the next entry's menu, or to Cooked this when none is left. A recipe never cooked has no Cooked section at all.
10. **Words.** Explanations are one short sentence, or cut where the screen already says it. Safety, privacy, consequence and "why this is disabled" stay visible. The AI marks "Read by AI" and "Filled in by AI" stay.

## Why

1. The first ingredient is now inside a 1280 by 800 window and above the tab bar of a 390 by 844 phone, with a photo. Acceptance checks both, and that the ingredients stay in the window after the last of thirty steps.
2. One filled button on a screen says what the page is for. The rest are one tap away in a menu named for what it holds.
3. A line with its parts hidden is one line high, so a recipe of forty lines can be read and moved without scrolling past boxes.

## Costs accepted

1. Reordering a cookbook takes two more taps: the menu, then Change order, and Done to leave it.
2. The parts of an ingredient line are hidden until asked for, so changing a unit or a food takes a menu choice first.
3. Plan, Add to shopping, Cooked this, Download and Delete name a connection only once, in one line, and are not explained one by one.
4. A recipe's Cookbooks item is left out of the menu while the cookbooks cannot be read or the device is offline.

## Not chosen

1. **Keeping every ingredient part open and making them smaller.** Forty lines of five boxes are still a wall of boxes.
2. **A photo banner above the title.** It pushed the first ingredient off a laptop screen.
3. **Showing Change order as a button on the cookbook page.** It is a rare act and would be a second button beside the filled one.

Added later: see [0173](0173-the-recipe-page-and-how-it-went.md): the header, the buttons and the "Cooked" section of points 1, 2 and 9 are replaced, and "History" is called "Versions".

Added later: see [0180](0180-the-recipe-page-is-the-editor.md): point 7, the editor, is replaced.
