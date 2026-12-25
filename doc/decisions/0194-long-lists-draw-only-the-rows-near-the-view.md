# 0194: Long lists draw only the rows near the view

Date: 2026-12-25. Status: accepted.

## Context

The Recipes page put every card in the page at once. With 1000 recipes, a production build on a phone profile (Chrome with the processor slowed four times) stopped answering for 1.5 s when the page opened and 1.4 s when a search was cleared. A cookbook of 500 recipes, its order rows, "Add recipes" and a long shopping list had the same problem. Going back from a recipe always landed at the top of the list.

## Decision

1. **`ui/AppLongRows.vue` draws the rows of any list that has no small limit.** It draws the rows within 1500 px of the view and takes the others down. It stands inside the list element the page already has, so a grid, a sortable list and a scrolling panel all use it.
2. **Every row keeps its `li`, with its title in it.** Its height is the one it last had, or the average of the drawn ones.
3. **A list of 24 rows or fewer is drawn whole.** A page with several lists shares the 24 rows drawn at once (`shareDrawnFirst`).
4. **The row with the focus, and the row a panel is open on, are never taken down.**
5. **Going back to any page returns to where it was left** (`restoreScrollPosition.ts`), once the page is long enough. It stops when the person scrolls first.

## Why

1. Drawing was nearly all of the cost; the recipe list is one answer of the API and is quick.
2. A real `li` with the title keeps the browser's find in page and the number of items a screen reader says, with no extra attributes.
3. Drawing the rest in growing batches ends with the same 17,000 elements, which each later change has to go through.
4. Loading the recipes in pages would move the search, filters and counts to the server, for no gain in speed.

## Considered: Nuxt UI's `ScrollArea`

Nuxt UI has virtual scrolling, built on TanStack Virtual, in `ScrollArea` and in its table, tree and pickers. Recipes was built with `ScrollArea` and compared on 1000 recipes, in production builds in Chrome.

| | `ScrollArea`, tuned | `AppLongRows` |
|---|---|---|
| Open Recipes, phone profile slowed four times, longest block | 66 ms | 120 ms |
| Clear a search, same profile | about 60 ms | about 95 ms |
| Titles find in page can see | 40 of 1000 | 1000 of 1000 |
| Back from a recipe | exact | exact |
| Place after a reload | 26 to 116 px off | 0 to 7 px off |

It was not chosen:

1. Find in page sees only the drawn cards.
2. It took about 100 lines of our own for Recipes alone: to follow the scrolling of the page (on a phone the list went blank without it), to give it a whole row of cards at a time (its own columns left the rows uneven), and to remember heights for going back.
3. It places `div`s by position, so the cookbook order list would need its dragging reworked. That was not tried. Two ways to draw long lists would cost more than the 50 ms they save.

## Costs accepted

1. A row far from the view has no link or button until it comes near, so a screen reader's list of links holds only the drawn ones.
2. After a jump with the scroll bar, rows never drawn have an average height. Chrome and Firefox hold the view still when a row above it is drawn; a browser that does not may shift by a few pixels.
3. Heights are kept while the app is open. After a reload the place is close, not exact.
4. A test of a list with more than 24 rows says which rows are near with `test/rowsInView.ts`.
