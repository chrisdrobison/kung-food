# 0071: MCP cookbook tools

Date: 2026-12-14. Status: accepted.

## Context

Issue 300, Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). Cookbooks ([ADR 0041](0041-cookbooks.md)) are how a household groups its recipes, and the recipe list can be narrowed to one (issue 295). An assistant asked "what is in our weeknight cookbook?" has no way to answer. Out of scope: tools that change a cookbook, and OAuth.

## Decision

1. **Two read tools, `list_cookbooks` and `get_cookbook`, offered to every token** like `search_recipes`: read-only, idempotent, closed world, no permission. `list_cookbooks` answers each cookbook's id, name, description and recipe count; `get_cookbook` takes an id and answers the cookbook's recipes, id and title, in the cookbook's own order, enough to follow with `get_recipe`.
2. **They send the app's own queries.** `ListCookbooks` and `GetCookbook` go through the bus with the caller the token resolved to, so the household scope, the order and the refusal of an unknown cookbook (`NoSuchCookbook`) are the handlers', and none is repeated in the tools or their tests. A cookbook of another household is the same refusal as one that does not exist. No query is added.
3. **`search_recipes` gains an optional `cookbookId`**, passed as the `CookbookId` of `ListRecipes` (issue 295), so the cookbook narrows the search as it narrows the recipe list in the app. An id that is not an id, and an unknown cookbook, are tool errors that point to `list_cookbooks`.

## Costs accepted and limits

1. `get_cookbook` lists every recipe of the cookbook; a cookbook holds at most the app's own limit ([ADR 0041](0041-cookbooks.md)), so no paging is added.
2. Changing a cookbook (a new cookbook, adding, removing or ordering recipes) stays in the app until a later tool with its own permission.

Added later: `get_cookbook` names each recipe's section, see [0101](0101-sections-in-a-cookbook.md).
