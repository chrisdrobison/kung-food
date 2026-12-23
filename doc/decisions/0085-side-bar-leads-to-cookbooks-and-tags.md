# 0085: The side bar leads to cookbooks and tags, and recipes are a photo grid

Date: 2026-12-15. Status: accepted.

## Context

Epic 340, issue 342. After [0084](0084-control-sizes-follow-the-pointer.md) the recipe list was still a column of rows with a search box, a tag filter, a cookbook select and two buttons above the first recipe, and no way to reach a cookbook or a tag from another screen.

## Decision

1. **The side bar** (1024 px and wider) holds, under the main links, a Cookbooks group and a Tags group of 5 entries each: most recipes first, ties by name (`topEntries`). A chosen entry beyond the first 5 is shown too. "Show all 7" opens the rest in place and becomes "Show fewer". A group with nothing in it is not drawn. The groups scroll; the main links and the account stay put.
2. **An entry** is a link to `/recipes?cookbook=<id>` or `/recipes?tag=<label>` and nothing else, so it drops any other filter. It is marked `aria-current="true"` when chosen, is named "dinner, 8 recipes" and shows the count. The entries are lists named by their headings, inside the one Main navigation. Recipes in the main links goes to `/recipes` with no query.
3. **Offline** the Cookbooks group says "Cookbooks need a connection." and the tags are counted from the saved recipes.
4. **Under 1024 px** one scrolling row of the same 5 and 5, as toggles without counts: tags add up, one cookbook at a time.
5. **One store** (`useRecipeGroups`) holds the cookbooks and tags for the side bar and the recipe list. It reads only while the shell's chrome is shown to a signed-in account, keeps the newest answer, and is dropped when the household or the account changes. It reads again when a recipe, a tag or a cookbook is changed on this device (`recipesChange.ts`, called by the sources), when the recipe list opens and when the connection returns. Changes by someone else show at the next of those.
6. **The controls** are one line with the side bar (title and number of recipes, search, Filter, Add) and two below it (title and Add; search and Filter), with Add and Filter as named icons. Add is the one filled button and opens a menu of the four ways to add. The Filter sheet holds every cookbook, every tag, "Edit cookbooks" and "Edit tags", which is where a tag is renamed ([0072](0072-renaming-and-merging-tags.md)). A choice applies at once. While a filter or a search is on, a line says what is shown and has Clear.
7. **A recipe** is a card: from 640 px a grid of 4:3 photos at least 13 rem wide, below that a row with a 60 px photo. Its line is "40 min · cooked 2 days ago", the time alone or when it was cooked alone. A name is cut after two lines in the grid. Tags no longer show in the row.
8. **Time on the list.** `RecipeListItem.totalMinutes` is the recipe's total or, when it has none and has both prep and cook, their sum: the rule of the recipe page. The plain list, a search and a cookbook all give it. The sum is never stored, and the week plan keeps reading the stored total.

## Why

1. A person who wants "the dinner recipes" or "the Sunday cookbook" should be one tap away from any screen, and a list should start near the top of the screen: the first recipe starts at 74 px on a 1280 by 800 window and 160 px on a 390 by 844 phone.
2. Counts from one store keep the side bar and the list from disagreeing.

## Costs accepted

1. The counts can be stale for a change made on another device until the next read.
2. Offline the cookbooks cannot be chosen; the tags are only as complete as the saved list.

## Not chosen

1. **Choosing or pinning the entries.** The top 5 by use need no setting; it can follow.
2. **A cookbook entry that opens the cookbook page.** The list filtered by a cookbook keeps the search and the grid; the cookbooks page is one link away.
3. **Live counts** (pushed over SignalR). A read at the moments above is enough for a household.

Added later: see [0169](0169-green-bars-new-type-and-two-greens.md) for the side bar, which no longer has a Tags group.

Added later: see [0172](0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md): the recipe list's quick filters and Filters panel, which replace the chip row and the Filter sheet.
