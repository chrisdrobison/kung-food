# 0173: The recipe page starts with its picture, and its cooks are in a panel

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 551, the fourth slice of [the design upgrade](../plans/12-design-upgrade.md). It replaces parts of [0086](0086-ingredients-first-and-one-line-editor.md), [0153](0153-nutrition-per-serving.md) and [0160](0160-one-scale-and-units-row.md).

## Decision

1. **Half the header is the picture** from 1024 px; narrower it is on top, with Back on it. A recipe with no photo has its drawn cover there. A long title is drawn smaller, so the first ingredient stays in a 1280 by 800 window.
2. **The buttons** are Start cooking (orange, the one filled button), Plan, Shop and "…". "I cooked this" is in "…" and in the history. On a phone Shop is in "…" too.
3. **One line says how it went**: each person's latest verdict and "Cooked 4 times". It opens **How it went**, a side panel with every cook. The form for a cook shows in that same panel and goes back to it.
4. **"How was it?"** is the one form for a cook, new or changed: four buttons for each person instead of a list to choose from. Pressing the one that is on takes it off.
5. **The newest note is above the steps**, as "Note from last time", or with its date when a later cook had none. The API gives it in the recipe's cook log summary (`lastNote`), so it shows offline. Nothing new is stored.
6. **A time in a step has a button that starts cook mode's timer** on the page itself. The list of timers stands at the foot of the window, and cook mode carries them on.
7. **Pantry marks only where there is something to do**: Low, Buy, Substitute, Suggestion, Check. The API says when a food is low (`low` on a line's fit). The pantry's words go under the list.
8. **Nutrition is a section under Notes**, not a tab beside Instructions.
9. **Source, copied from and tags** are at the foot of the page.
10. **"History" is called "Versions"**, because history now means cooks.

The app differs from the drawings on purpose: on a phone the history and the form are sheets from the bottom, as every panel is, not pages of their own; the parts of the recipe stay tabs there, with servings and units above the ingredients; the facts on a phone give prep and cook apart, not their sum; the form is called "How was it?" with the recipe's name under it, since "How was the lentil soup?" cannot be made from every title; and a cook's menu, its scale and a verdict's note are kept.

## Why

1. The food is what a recipe is chosen by, and it was a 15 rem picture in a corner.
2. The verdicts and the last note are what a household needs when it cooks a dish again. They were under the whole recipe.
3. A tick on every line hid the two lines that needed something.
4. Deleting a cook still asks first. Undo would have to record it again, which loses who recorded it, the planned dinner it answers, and a verdict of someone who has left.

## Costs accepted

1. On a phone about three ingredients are above the tab bar, where six were.
2. "I cooked this" is a tap further away.
3. "6 servings" on a cook is worked out from the yield the recipe has now, not the one it had then.
4. A timer rings only while the recipe's page or cook mode is open, as before.
5. A line that an own item of the pantry covers is never marked Low.
6. A person's initial can have another colour here than on the list when the list was never read on this device.
7. Without a mark, a food in the pantry looks the same as a staple the app assumes is there. The info text says so.

## Not built

Cook mode's own look, the shared recipe's header and the recipe editor. Each is a later slice of [plan 12](../plans/12-design-upgrade.md).

## Not chosen

1. **Reading the cooks to find the last note.** A second request on every visit, and nothing offline.
2. **A timer button that opens cook mode.** Someone who reads the whole recipe while cooking does not want to leave it.
3. **All parts under each other on a phone.** The steps of a long recipe would be several screens down.
