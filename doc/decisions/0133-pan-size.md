# 0133: Pan size, scale a recipe to the pan you have

Date: 2026-12-19. Status: accepted.

## Context

Issue 468, a slice of epic 26, on top of [ADR 0106](0106-scale-from-an-ingredient.md) (scale from what you have), [ADR 0132](0132-count-bridge.md) (its dialog and rounding) and [the measurement and scaling plan](../plans/04-measurement-and-scaling.md) (scenario 7). A recipe that says "grease a 9-inch round cake pan" could not be scaled to the 9x13 dish a cook owns without working out the areas by hand.

## Decision

1. **The factor is an area ratio, in the Kitchen engine.** `PanScale.Factor(recipe, yours)` is the area of your pan over the area of the recipe's, exact. A `Pan` is a shape (round, square or rectangle), its size or sizes and a length unit (`PanUnit`, inch or centimetre), each pan with its own unit, so a recipe in cm scales to a pan in inches. Round is π × d² ÷ 4, square s², rectangle width × length. 1 in is 2.54 cm exactly. There is no factor when any size is zero or less. TypeScript `panFactor` is the port. The rows are in `src/fixtures/kitchen/pan/pan.json`, and C# and TypeScript both pass them.
2. **π is 355/113.** Quantities are exact rationals, and π is not one. 355/113 is off by under one part in ten million, far below what a cook can measure in a pan, and it keeps the factor an exact fraction the rest of the app already handles. A round pan against a round pan cancels it, `(d₂ ÷ d₁)²`, so the common case has no approximation at all.
3. **The offer is `AnchorScale.Offer`, unchanged.** The 100× and hundredth limit, the sentence and the buttons are the ingredient dialog's.
4. **The reader is TypeScript only.** Reading `9x13`, `9 by 13`, `8 in square` or `23 cm round` out of what a person typed, and a pan out of a step's words, is text reading, not quantity maths, so there is no C# twin and no fixture. It lives with the recipe page (`panReader.ts`) and a Vitest table covers it. Numbers are whole, decimal or a fraction (`8 1/2`); a size alone is round and no unit is inches. In the steps a size counts only when a pan, tin, dish, skillet, plate or springform follows it in the same sentence, with a unit, a `x`/`by` pair or `round`/`square` after the number; the first match in step order wins, so in "9x13-inch (23x33 cm) pan" the inches count. A size followed by bundt, tube, ring or muffin, a size in cups, and a loaf pan with one number are not read. The dialog fills the recipe's pan in the canonical form (`9 in round`, `8 in square`, `9x13 in`, `23 cm round`).
5. **The dialog.** `Scale to your pan` is a quiet button beside `Scale from what you have` on the recipe page and in cook mode, shown only when the steps name a readable pan. Two fields, `Recipe's pan` (filled in, editable) and `Your pan`, each saying how it read its text (`Round, 9 in across`, `Square, 8 in`, `Rectangle, 9 × 13 in`) or `Write a pan as 9x13, 8 in square or 23 cm round.` The sentence adds the oven: `Scales the recipe by about 2×. Keep the oven temperature and check doneness early.`
6. **Nothing is stored and nothing changes on the server.** No API, schema or OpenAPI change.

## Checks

The area factor: the shared fixture rows, once, in the Kitchen tests and the web Kitchen tests. The reader (steps and typed): a Vitest table. The dialog (button shown or not, descriptions, sentence, buttons, refusals): Vitest.

## Not built

Pan depth; Bundt, tube, ring, muffin, oval and sheet-pan presets; a recipe whose steps name no pan size; a pan stored on the recipe or set in the editor; remembering which pan set the scale; a note beside the recipe's times on the page; rewriting the step text for the new pan; a cook-time number; pan scaling in the shared recipe view, the planner, the shopping list and MCP.
