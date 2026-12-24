# 0175: The week plan has a shelf and a panel

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 555, the sixth slice of [the design upgrade](../plans/12-design-upgrade.md). Filling a week meant a dialog for every day, changing a meal meant a menu and a form, and Suggest meals was a sheet with its own draft of the week. It changes [0088](0088-the-week-at-a-glance.md) in part. The web app only: no API is new, and nothing new is stored.

## Decision

1. **A shelf of dinners** stands at the foot of the plan: the recipes not in the open week, at most 24, those somebody's latest verdict refuses last, then the fewest things to buy, then the longest since cooked. It stays in view when the window is at least 600 px high below 1024 px wide, and 800 px from there, counted in the reader's text size. "Have it all" is said only when no substitute is needed, as on the recipe list.
2. **Placing is press then press, or drag.** A pressed card is held until it is placed or put back. On a meal from today on that is not cooked it swaps; anywhere else on a day it adds. A mouse also drags cards and planned meals; a finger does not drag. Each has Undo, except a swap of a meal with leftovers, which asks first. Removing a meal has Undo, except a cooked one, which would come back without its cook.
3. **A meal is one button** that opens a side panel: who is eating, how much to cook, what to buy, the note, and Start cooking, Plan leftovers, Move and Remove. There is no Save: changes are sent half a second after the last one and on closing, and a change that fails goes back.
4. **Suggest a dinner is the same panel.** It asks at once and again on each change. Adding a dish keeps it and turning a day off leaves it out, so Keep and Leave out are gone. Who eats and the time limit hold for all the chosen days. The wish box opens from "Add a wish", so the first dish is in view.
5. **Seven columns from 1024 px**, with no block and no lines; narrower, a row per day. One DOM.
6. **The plan reads the kept week offline**, as Tonight does. Everything that changes it is off.
7. **Changes wait their turn.** The page sends one change at a time and queues the next, so a press during a save is not lost.

## Why

1. A week is filled by looking at dinners, not by searching for names.
2. Press then press works with a finger, a keyboard and a screen reader; dragging is a shortcut.
3. One panel beside the week keeps the week in sight while a meal or a suggestion is changed.

## Costs accepted

1. With the panel open at 1280 px a column is about 80 px wide, so names are cut at three lines.
2. The panel has no typed scale: a scale such as ⅓ is kept, and the next step leaves it.
3. Different people on different days take one Suggest per group.
4. Cooking and editing a meal take one more press than a menu did.
5. A cooked meal removed by mistake has to be added and recorded again.

## Not built

The live shopping list beside the week, "Adds 1 thing", choosing what to buy, swapping two days in one drag, dragging with a finger, and live updates of the plan.

Added later: see [0176](0176-the-list-beside-the-week.md) for the list beside the week, what a held recipe adds and choosing what to buy.

## Not chosen

1. **A drag library.** The browser's own drag does what a mouse needs, and touch uses press then press.
2. **A Save button in the panel.** Closing without it would lose the change.
3. **A swap endpoint**, for [0174](0174-tonight-is-the-first-page.md)'s reason.
