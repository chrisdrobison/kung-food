# 0176: The shopping list stands beside the week

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 557, the seventh slice of [the design upgrade](../plans/12-design-upgrade.md). A member planning a week could not see what it would add to the list, and the dialog that added it showed recipes, not things. It changes [0052](0052-shopping-list-from-a-week.md) in part.

## Decision

1. **A preview is a query.** `PreviewWeekOnShoppingList` answers the household's list as it would be with the named meals, and a recipe held over the week, on it. It uses the adding rules and writes nothing. It says which items are new or have another amount, and gives what the meals need on their own, each thing with the ingredient lines it comes from. The sums stay on the server.
2. **A planned meal remembers the scale it was last put on the list at.** It is added while that is its scale. Only meals from today on that are not added, not cooked and not skipped count as still to put on, so a thing left out, or bought and cleared, is not asked for again. A new or swapped meal and a changed scale do count.
3. **A recipe's meals go together.** The list keeps one share per recipe, so when one of its meals is not added, all its meals to shop for are sent.
4. **Things can be left out** by line id (`leftOut` on the add), as when one recipe is added.
5. **The column** stands beside the week from 1280 px: the list with the week on it, a plus on each thing not on it yet, and what a held recipe would add. An open panel takes its place and has one line of it at the foot.
6. **Below 1280 px** a row under the heading says how many things are to put on the list, and only when there are some.
7. **Shop for this week is a side panel** and replaces the dialog: the dinners, then the things they need, both with a tick. What it added is told by a toast.

## Why

1. The list is what a week costs in shopping, so it is worth seeing while a dinner is chosen.
2. Comparing with the list alone would ask again for everything already bought and cleared.
3. A preview made in the browser would need the food matching and weights it does not hold.

## Costs accepted

1. A held recipe is counted at 1× and beside the dinners there are. What a swap would take away is not shown. The shelf offers no recipe the week already has; were one held, its share would be replaced, not added to.
2. A dinner removed or swapped leaves its things on the list, as before.
3. A meal added before this change counts as not added until it is added once more. If its things are on the list at the same amounts, nothing is shown.
4. A recipe put on from its own page does not mark the planned meal.
5. A scale made smaller counts as something to put on the list, because the amounts there are then wrong.
6. The preview is asked for again on every change of the week, the list or what is held.
7. The drawn phone header has a cart with the list's count. The row says what is still to do, and the header has no room for one more button.

## Not built

"2 to buy" on the days while the panel is open, Undo of an add, keeping what was unticked when the panel is closed without adding, and taking a removed dinner's things off the list.

## Not chosen

1. **Only a list of what is missing.** The amounts of things needed by two dinners would be wrong until they were added.
2. **Keeping the list in step with the plan by itself.** The list is what the household agreed to buy, and a changed plan must not change it in the shop.
3. **A mark on the week** instead of on each meal. It could not tell a dinner planned after the add.
