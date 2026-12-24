# 0104: What is left after cooking: code works out the pantry's change, the member confirms it, one call can undo it

Date: 2026-12-17. Status: accepted.

## Context

Issue 385, capture flow 5 and behaviour 10 of [plan 06](../plans/06-shopping-pantry-collaboration.md). The pantry ([ADR 0079](0079-pantry-by-hand.md)) holds what the house has, and "I cooked this" ([ADR 0045](0045-cook-log.md), [ADR 0054](0054-how-did-it-go.md)) records a cook, but cooking left the pantry as it was, so it drifted. Cooking must not change the pantry by itself ([hard rule 3](../../CLAUDE.md#hard-rules)).

## Decision

1. **After a new cook is saved, the same sheet asks "What is left?".** `GET /pantry/recipes/{recipeId}/use?scaleNumerator=&scaleDenominator=` reads a proposal and changes nothing; `PUT /pantry/stock` (1 to 100 entries of stock, state, amount and use-by day, each stock once, all or nothing, one version step and one notice) sets what the member confirms. Undo is the same call with the earlier values. Changing an earlier cook does not ask. No row, or a proposal that cannot be read, closes the sheet as before.
2. **Code works it out; no model is asked.** `PantryUseProposal.Of` (Domain) gives one row for each catalogue food of the recipe's lines that is have or low somewhere, once, in recipe order with the changed rows first. Lines with no text, foods the catalogue does not know and foods not on hand are left out.
3. **Only one stock of a food is taken from:** the earliest use-by date, then the first in the household's location order.
4. **A stock with an exact amount** has the recipe's lines at the cooked scale taken off in its own unit (`PantryUse.Of`, Kitchen). The same dimension is converted exactly. Volume against mass, or a count against either, goes by the food's weight portions through `FoodWeigher` and is marked an estimate; a volume stock takes the same share of its own weight. A range counts its low end and an approximate amount its number. A plain count takes only a counted line, not one counted in parts of the item (clove, stick, slice, piece, leaf, sprig, stalk, pod). If a line that states an amount cannot be worked out, or none does, the stock is proposed unchanged. Nothing left, or less, is Out with no amount; otherwise the state stays.
5. **A stock with no amount** goes one step down (have to low, low to out) for vegetables, fruit, meat, poultry and seafood, and stays for any other food.
6. **Rounding.** What is left is exact unless its denominator is above 1000, then the nearest thousandth (a result of 0 is Out). This does not break "stored quantities are exact" ([hard rule 4](../../CLAUDE.md#hard-rules)): it is a proposal, the member confirms the rounded number, and that number is stored exactly. The amount used is only shown, and is rounded the same way when it is too large for an amount.
7. **Last write wins between devices,** as every pantry change. Undo restores what the rows had when the member pressed Update, not what another device did since.
8. **On the page.** The step is in `CookLogDialog`, so the recipe page, cook mode (night theme) and `/plan` get it. Each row shows the food, a muted line (location, and "Had 12, used 4" or "Had 1 kg, used about 120 g" when worked out), a field with what is left and the state button. The member edits, presses "Update pantry" (only rows that differ from before are sent) or "Skip". "Pantry updated." offers "Undo" and "Done". Online only.

## Costs accepted

1. The estimate rests on USDA portions and the line's words, so "about" can be off. The member sees it and edits it.
2. A cook that uses several stocks of one food takes all of it from one.
3. A line that cannot be read stops the whole stock's proposal, not just the line: a partial subtraction would be wrong more often than none.
4. Another device's change between the proposal and Update is overwritten for the rows sent.
5. The browser does not repeat the maths, so there is no TypeScript port and no golden fixture; the C# tests are the check.

## Not built

Taking an amount from several stocks of one food, substitutes used, leftovers as stock, putting stock back when a cook is deleted, MCP `log_cook` proposing it, remembering what was used, barcode and receipt capture.

## Not chosen

1. **Changing the pantry when a cook is saved.** It would guess wrong silently and break "AI proposes, people approve" in spirit; the member confirms.
2. **A model to read the lines.** The numbers are code's job ([hard rule 3](../../CLAUDE.md#hard-rules)), and the lines are already parsed.
3. **Rounding every left amount to a thousandth.** A third of a cup would stop being a third.

Added later: see [0179](0179-cook-mode-get-ready-one-step-and-how-it-went.md): "Done" replaces "Update pantry", Undo is on a toast, Have, Low and Out stand side by side, and cook mode asks on its own screen.
