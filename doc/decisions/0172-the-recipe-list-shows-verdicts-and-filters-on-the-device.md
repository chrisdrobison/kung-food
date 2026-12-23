# 0172: The recipe list shows verdicts and filters on the device

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 549, the third slice of [the design upgrade](../plans/12-design-upgrade.md). The drawings show on each card what the people who eat at home thought, and filters that say how many recipes each would leave.

## Decision

1. **The list carries verdicts and cookbooks.** `GET /recipes` and its search give each recipe the newest verdict of each eater in the household now, and the household's cookbooks that hold it. Nothing new is stored. A shared cookbook's list has neither.
2. **All narrowing is on the device.** A search sends only the words. Liked by, time, "We have everything", never cooked, cookbook and tags are applied to the full list or to the search's answer, keeping its order. The API keeps its `tag` and `cookbook` parameters.
3. **A search gives at most 200 recipes**, not 50.
4. **Every filter is in the address**, so a reload, Back and a shared link keep it.
5. **Quick filters and active chips are one row**, so a pressed quick filter keeps its place and focus. With the panel open, or under 1024 px, the row holds only what is on.
6. **Counts are live.** A cookbook is counted in place of the chosen one, a tag on top of what is chosen. A choice that would leave nothing is greyed unless it is chosen.
7. **"How was it?"** stands on a recipe cooked in the last 7 days with no verdict for that cook, and opens that entry in the panel.
8. **Each person has a colour**, one of six, from their place among the people with a verdict.

The app differs from the drawings on purpose: the time chip says "30 min or less", not "Under 30 min", since 30 minutes passes it; the panel has an Order section, which keeps "Fewest to buy" and "Use soon"; and the phone's button says "Filters".

## Why

1. The counts must be right for every choice before it is made. The list is already on the device, and the rules then work offline.
2. A search capped at 50 could hide, once filtered, a recipe the household has.
3. The verdicts are what a household chooses a meal by, so they are on the card and not one tap away.

## Costs accepted

1. The list's answer is larger, and every list read also reads the cook log's verdicts and the cookbooks' memberships.
2. A search that matches more than 200 recipes is narrowed from the best 200.
3. A verdict given by someone who has left the household is not shown.
4. A person's colour can change when someone new gives a first verdict.
5. "Can make now" needs the pantry, so it needs a connection.
6. The pantry is matched against every recipe each time the list opens, not only when it is asked for.

## Not built

Verdicts in a shared cookbook, and the other slices of [plan 12](../plans/12-design-upgrade.md).

## Not chosen

1. **Filtering and counting on the server.** Every choice would cost a request per count, and offline would need the same rules a second time.
2. **Keeping the verdicts in the recipe's summary.** A second home for what the cook log holds, to be kept in step on every change.
