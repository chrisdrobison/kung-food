# 0106: Scale from an ingredient: the factor is what you have over the line's amount, exact, with a rounding to a sensible multiplier offered

Date: 2026-12-17. Status: accepted.

## Context

Issue 390, the first slice of anchor scaling in epic 26, on top of [the measurement and scaling plan](../plans/04-measurement-and-scaling.md) (behaviour 4), [ADR 0035](0035-yield-times-and-notes.md) (servings scaling: an exact factor, a range by its low end) and [ADR 0047](0047-weight-view.md) (the browser scales with the Kitchen port). A cook has a 2.3 lb package of chicken and a recipe that wants 1½ lb, and wants everything scaled to what is in the package.

## Decision

1. **The factor is exact.** `AnchorScale.Factor(line, have, haveUnit)` is the amount on hand over the line's amount, both converted to the base unit of one dimension (g against lb, mL against cups, a count against a count). A range line counts its low end, as servings do; an approximate line counts its amount. There is no factor for a to-taste line, a line of zero, an amount on hand of zero or less, or two dimensions, a count against a weight included.
2. **The multipliers** are ¼, ⅓, ½, ⅔, ¾ and every half from 1 to 10. `AnchorScale.Offer(factor)` gives the nearest one when it is not the factor itself and is within a tenth of it (|multiplier − factor| ÷ factor ≤ 1/10, the edge included); otherwise nothing. Two equally near give the smaller, so the member never needs more than they have. A tenth keeps the rounding to what a cook would call the same amount; a factor that is a multiplier already is never offered. The rounding is only offered, never applied on its own.
3. **The limit of 100 times and a hundredth** is a rule of what the page applies, not of the factor: the Kitchen function answers any factor, and the dialog refuses one above 100 or below 1/100 (`anchorResult`). It is tested once, in the dialog.
4. **Fixtures first.** The rows are `src/fixtures/kitchen/anchor/anchor.json`; C# (`AnchorScale`) and TypeScript (`anchorFactor`, `anchorOffer`) both pass them, and no other test repeats the rules.
5. **Nothing is stored.** The result is the recipe view's scale, kept on the device as it is today. Which ingredient set it is not remembered, because a scale is a factor and the page shows it as one. The factor can be a long fraction (1000 g against 1½ lb is 200000000/136077711), so `isScale` allows up to 30 digits on each side, and `factorWords` names the exact fraction only when both its numbers are under 100 ("about 1½× (23/15)"; a longer one is "about 1½×").
6. **On the page.** A quiet button "Scale from what you have" under the Scale choices, on the recipe page and in cook mode, shown when at least one line has an amount above zero. It opens a dialog: the line (as written, in recipe order), the amount on hand (a whole number, a decimal of up to three places, a fraction or a mixed number, above zero), a unit of the line's dimension starting on the line's own (weight: oz, lb, g, kg; volume: tsp, tbsp, cup, fl oz, mL, L and the line's own unit if it is another; none for a count) and one line that says what the scale would be. With a multiplier offered the buttons are "Scale exactly" and "Round to 1½×"; otherwise "Scale". After scaling the page shows the factor as it shows any other: servings in the stepper when the recipe has a yield, otherwise "Scaled by about 1½×". `AppDialog` gained a `portal` so the dialog is drawn inside cook mode's night scope.
7. **No API change.** Nothing touches the server, so there is no acceptance journey and no integration test.

## Why no weight for a count line

A weight for a line written as a count or in cups needs the food's weights (the plan's count bridge, behaviour 5), which are estimates ([ADR 0046](0046-food-weights.md)). An exact factor from an estimate would be shown as exact. A weight against a line of another dimension has no factor, and the dialog never offers a unit of another dimension.

## Not built

A weight for a count or cup line, scale modes (discrete, sublinear, fixed, to taste), pan size, correcting a weight per household, remembering which ingredient set the scale, showing "scaled to 2.3 lb chicken" on the page, taking the amount from the pantry, anchor scaling in the shared recipe view, the planner, the shopping list and MCP, and tuning the tenth or the multiplier list with real use.

Added later: scale modes (discrete and sublinear) are built, see [0129](0129-scale-modes-discrete-and-sublinear.md).

Added later: a weight for a count or volume line is built, see [0132](0132-count-bridge.md).

Added later: pan size is built, see [0133](0133-pan-size.md).
