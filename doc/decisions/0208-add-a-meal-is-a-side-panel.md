# 0208: Add a meal is a side panel of recipes

Date: 2026-12-26. Area: planning, web app. Status: accepted; its decision 8 is superseded by [0692](0692-leftovers-and-something-else.md). Built by issue 626.

## Context

Add a meal was a small centred window with every recipe as one bare button. A long name made it wider than the window, and with many recipes the search field scrolled away. [Plan 12](../plans/12-design-upgrade.md) keeps a centred window for yes or no, and a side panel for looking something up.

## Decision

1. **A side panel**, a sheet from the bottom on a phone ([ADR 0171](0171-side-panel-undo-on-a-toast-and-drawn-covers.md)). The search field and the chips stand above the part that scrolls (the panel's `bar` slot), so nothing, a row with focus included, goes behind them, and Leftovers and Eating out stay at the foot.
2. **A row is a picture, the name on two lines at most, the time and last cook, the days it is planned for this week, and what is to buy.** Pressing it plans the recipe.
3. **The order and the chips are the shelf's** (`planShelf.ts`): refused last, then the fewest to buy, then the longest since cooked. A search keeps the server's order.
4. **On the plan it stands beside the week** from 80rem, so pressing another day changes the day. It is one of the page's panels, and only one is open.
5. **A meal added from it on the plan can be undone** from the toast, as one put on a day from the shelf can.
6. **The search field has focus at the start only with a mouse**: on a touch screen the keyboard would cover the recipes.
7. **Without a connection it is switched off**, with the reason under the chips.
8. **Leftovers is disabled, not missing, when no meal can have them**, with the reason behind an info button.

## Costs accepted

1. The panel and the shelf both list recipes when the week is wide enough for both.
2. On Tonight the order can change once, when the pantry's answer comes after the recipes.

## Not chosen

1. A larger centred window: it hides the week the meal is for.
2. Staying open after a meal is added: most people add one, and the Undo and the new meal would be behind the sheet on a phone.
