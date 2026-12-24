# 0177: The shopping list by type or by dinner, with a cart

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 559, the eighth slice of [the design upgrade](../plans/12-design-upgrade.md). The list was grouped by the thirteen groups of the food catalogue, kept ticked things among those still to buy, and could not say "buy more than the recipe needs". It changes [0048](0048-shopping-list.md), [0081](0081-checked-items-to-the-pantry.md) and [0087](0087-shopping-and-pantry-in-one-line-rows.md) in part.

## Decision

1. **Seven types.** The app folds the catalogue's groups into Produce, Dairy, Meat and fish, Bakery, Cupboard, Drinks and Other. The API and the assistant's tools keep the thirteen. Inside Cupboard, foods of one group stay together.
2. **By dinner** is the other order: a group for each recipe with its next planned day, then everything else. A thing two dinners need is once, under the first, and names the others.
3. **A ticked thing goes to the cart** and leaves its group. The cart opens under the list, and on a phone above the add field.
4. **An item's amount can be changed.** The item keeps the changed amount beside its lines, and the list gives both: the amount to buy and what the lines come to. It stands while the lines with an amount are the same. The app reads the typed text with the Kitchen line reader and sends an exact amount, so it works offline and waits with the ticks.
5. **An item opens in a side panel**, which has the amount, what it is for, "We have it already" and "Take it off the list". It replaces the menu on the row.
6. **Putting away empties the cart.** What is ticked goes into the pantry as Have; the rest only leaves the cart.
7. **Foods the pantry has low or out**, and the list does not have, are offered as chips.
8. **Rows have two lines**, about 60 px. 0087 kept them to one.

## Why

1. A shop has a few places to walk to, and thirteen headings over a list of twenty things is mostly headings.
2. What is left to buy is the question in the shop. Ticked rows among the others hide it.
3. A changed amount that outlived a new dinner would leave its food short without a word. The sum is right again, and the member can change it again.
4. After putting things away nothing in the cart is still to do. 0081 did not clear the list because that would hide it inside another change; the panel now says it before the button.
5. The recipes a thing is for were cut to a few letters on a phone.

## Costs accepted

1. A second quick tap in the same place ticks the next thing, because the first has gone. It is in the cart, one press away.
2. A changed amount is lost when a dinner adds to it.
3. "2 cans" cannot be typed: no unit stands for a can, so the amount is 2.
4. An amount in two parts, such as "1 cup + 2 tbsp", can be replaced but not edited in part.
5. Putting away is two calls. When the second fails the pantry is right and the cart is still full; pressing again is harmless.
6. A thing ticked on another device in the moment of putting away leaves the list without going in the pantry.
7. "We have it already" chooses the place itself for a food the pantry does not hold, and says which.
8. The days need this week's plan and the next one's. A dinner planned later reads "Not planned yet".

## Not built

Undo of taking a thing off, emptying the cart and putting away; changing an amount through the assistant; guessing a food's place from what it is; taking a dinner off from its heading.

## Not chosen

1. **Folding the types on the server.** The assistant's tools and later per-shop orders want the finer groups, and only the app shows headings.
2. **Changing the lines' amounts.** They say what a recipe needs, and a recipe put on again would overwrite them.
3. **Adding a line for the difference.** Going below what is needed would take a negative amount.
4. **A thing under every dinner that needs it.** Ticking one would tick the other, and the counts would not add up.
