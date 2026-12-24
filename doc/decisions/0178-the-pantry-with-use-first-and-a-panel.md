# 0178: The pantry with what to use first and a panel for one item

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 561, the ninth slice of [the design upgrade](../plans/12-design-upgrade.md). The pantry gave every row a menu and a state menu, hid what was about to go off among the other rows, and said nothing about which recipes use a thing. It changes [0087](0087-shopping-and-pantry-in-one-line-rows.md) and [0165](0165-pantry-add-box.md) in part.

## Decision

1. **Use these first.** What is due within seven days or past, and is not out, stands above the locations as tiles, soonest first: three, then the rest behind "N more".
2. **A row is a name and a state.** Pressing the state steps it from Have to Low to Out and round. The change is sent 0.6 s after the last press, or at once when something else is pressed or the page is left, with Undo on a toast that puts back the state, amount and date from before the first press.
3. **An item opens in a side panel** with how much is left, the exact amount, the use-by date, the recipes that use it, where it is kept, "Add to shopping" and "Remove". It replaces the row's menu.
4. **The recipes come from the server**, `GET .../pantry/stock/{stockId}/recipes`: at most 20, fewest to buy first, judged as the recipe fits are.
5. **Low and out** is one line at the foot, with a button that adds to the shopping list what is not on it.
6. **The add box is in the header.** "Add to" shows at the top of what floats under it. On a phone a + button opens it over the whole screen.
7. **One filled header button:** "From a photo" when there is a model, else "Scan a barcode". The rest is in one menu.

## Why

1. What is about to go off is what a member opens the pantry to find out.
2. Most changes are one step down. A menu took two taps for each.
3. Waiting a moment keeps the taps on the way to Out from being saved one by one, and saving Out clears the use-by date.
4. A row of names and states is read at a glance; the rest is needed for one item at a time.

## Costs accepted

1. Stepping from Low to Have passes through Out.
2. A change waits 0.6 s before it is sent.
3. The exact amount and a later use-by date are one press away.
4. "Add 3 to shopping" adds all three; there is no choosing among them.
5. At most 20 recipes are listed.
6. The household's recipe list is read whole to answer.
7. Linked recipes are not looked into.

## Not built

Linked recipes in "Use it in"; choosing which low items to add; changing the pantry offline; guessing a use-by date.

## Not chosen

1. **A menu on the state.** Two taps for the commonest change.
2. **Sending every press.** Passing Out on the way to Have would clear the date.
3. **Amounts on rows.** The owner rejected them in the drawings.
