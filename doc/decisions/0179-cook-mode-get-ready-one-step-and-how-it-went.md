# 0179: Cook mode gets ready, shows one step with named timers, and asks how it went

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 563, the tenth slice of [the design upgrade](../plans/12-design-upgrade.md). Cook mode opened on step 1, put amounts inside the step's text, named a timer "Step 3", and ended by leaving for the recipe, with "I cooked this" behind a button. It changes [0039](0039-cook-mode.md), [0040](0040-cook-mode-timers.md) and [0104](0104-what-is-left-after-cooking.md) in part.

## Decision

1. **Get ready comes first.** The picture, the title, what is not in the house, the last note and every ingredient with a tick, then "Start cooking". A kept place or `?step=` skips it.
2. **A step is its number, its text and its ingredients.** Linked mentions are bold, with no amounts in the text. One bar per step shows the place, and a line says what comes next.
3. **Wide screens keep the ingredients in a column**, with the step's lines marked. A narrow one lists them under the step, and all of them in a side panel.
4. **The scale is in place**: servings with - and +, and "…" for the rest and the units.
5. **A timer is named by its ingredient** when the step links just one, else by the step. The step on screen shows its timers large; the others are rows above the foot, in every stage.
6. **"+1 min" on a finished timer** runs it again for one minute.
7. **Finish asks "How was it?"** for today at the scale cooked at. "Save" records the cook; "Later" leaves.
8. **"What is left?" follows**, with Have, Low and Out side by side, "Skip" and "Done", and Undo on a toast. The panels on the other pages do the same.
9. **Closing goes back** to Tonight or the plan when cook mode was opened from there, else to the recipe.

Web only: no API, domain or database change.

## Why

1. Finding out halfway that something is missing is too late.
2. Amounts in brackets made a sentence hard to read from the counter; they are beside it now.
3. "Rice" says which pot; "Step 3" needs remembering.
4. The end of cooking is when a verdict is easiest to give.

## Differs from the drawings on purpose

1. The progress bars are not buttons: they are too small to press.
2. The wide "How was it?" keeps an X, so there is a way out that does not forget the place.
3. What comes next is the next step's first sentence, cut by code, not written words.
4. A timer is named only when one ingredient is linked.
5. A row of "What is left?" keeps the food's place, and the field for a food with an exact amount.

## Costs accepted

1. A new cook is one press further from step 1.
2. The next line can be an awkward half of a long sentence.
3. "What is left?" does not survive a reload; the pantry can be changed by hand.
4. A timer still cannot alert when cook mode is closed.

## Not built

Voice; an alert when the app is closed; hand-written or model-written next words or timer names; naming or adding a timer by hand; opening a step from the progress bars.

## Not chosen

1. **Amounts left in the text.** They are now in view beside or under it.
2. **A panel for the scale.** It would cover the step being scaled.
3. **"I cooked this" as a button on the last step.** It was easy to leave without it.

Added later: see [0196](0196-ingredients-named-in-a-step-are-found-when-shown.md). The app also finds mentions when it shows a recipe.
