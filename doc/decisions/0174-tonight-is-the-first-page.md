# 0174: Tonight is the first page

Date: 2026-12-23. Area: planning, web app. Status: accepted.

## Context

Epic 543, issue 553, the fifth slice of [the design upgrade](../plans/12-design-upgrade.md). The app opened on the recipe list, and what to cook that evening was two pages away. It adds to [0051](0051-week-plan-by-hand.md), [0054](0054-how-did-it-go.md) and [0169](0169-green-bars-new-type-and-two-greens.md). The web app only: no API is new, and nothing new is stored on the server.

## Decision

1. **`/` is Tonight**, first in the side bar and the tab bar. Signing in, registering and joining a household lead there.
2. **The plan does not know lunch from dinner**, so tonight's meal is the first recipe of the day with no answer yet, then leftovers, then eating out, then the day's last meal. The others are listed under "Also today".
3. **The next five days** from tomorrow, across the end of a week, instead of "the rest of the week" as drawn. A phone shows tomorrow.
4. **The question is "How was it?"** with the dish and the day under it, not "How was the shakshuka?" as drawn, for [0173](0173-the-recipe-page-and-how-it-went.md)'s reason.
5. **Swap is add, place and remove**, with no new endpoint. It is not atomic: when a later step fails the page reads the week again and says both are planned. Undo does the same the other way round, and offers nothing for a dinner with leftovers, which went with it.
6. **With nothing planned the planner suggests** a dinner: its own proposal for today, pantry first `some`. No model is asked.
7. **Weeks are kept on the device** as recipes are. Tonight reads the kept copy when the server cannot be reached; the plan page still needs a connection. Tonight's recipe is read, so it is kept too.
8. **Cook mode answers the planned meal.** Its address carries the scale, the week and the meal. A meal removed meanwhile does not lose the cook.
9. **The You tab goes.** A phone reaches the account through the avatar on Tonight. A suspended household has no Tonight, so it keeps the tab. On a phone the picture is the link to tonight's recipe.
10. **Save is a second filled button** beside Start cooking, because it belongs to its own form.

## Why

1. The question at five in the afternoon is what is for dinner.
2. Five tabs are what fits, and the account is used seldom.
3. A question about last night is answered where the person already is.

## Costs accepted

1. From a page other than Tonight the account is two presses away on a phone.
2. A lunch planned before dinner is shown as tonight's until it is answered.
3. A swap that fails half way leaves two meals to tidy by hand.
4. The kept weeks can be older than the plan on the server; the page says that it is offline.
5. Visiting the plan writes each week it reads to the device.
6. A swap to leftovers can raise the scale of the meal they come from, and Undo does not lower it again.

## Not built

The dinner panel, Swap with a shelf of dishes, the plan's new look, the food panel, "last time" notes, taking a swapped dish's foods off the shopping list, a first-visit page, live plan updates and counts on the phone's tabs.

## Not chosen

1. **A swap endpoint.** The three calls exist, and a failure between them is visible and harmless.
2. **A meal time on a planned meal.** It is one more choice for every meal, to order two on the few days that have two.
3. **The recipe page as the offline copy of tonight.** It does not say which recipe tonight is.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). The plan page reads a kept week offline too.

Added later: see [0219](0219-a-member-chooses-the-start-page.md). A member chooses the start page; `/` leads to it, and Tonight is at `/tonight`.

Added later: see [0685](0685-more-in-the-phones-bottom-bar.md). Recipes is first in the tab bar and the side bar, and the account is under More there as well as on Tonight.
