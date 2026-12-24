# 0101: Sections in a cookbook: each recipe is in one section or none, and the cookbook's one order stays a flat list

Date: 2026-12-17. Status: accepted.

## Context

Issue 378, the first slice of epic 28, on top of [ADR 0041](0041-cookbooks.md), [ADR 0095](0095-editing-a-shared-cookbook.md), [ADR 0097](0097-a-public-page-for-a-cookbook.md) and [ADR 0043](0043-bringing-an-archive-back-in.md). A long cookbook wants headings ("Soups", "Bakes"). The suggestions the epic plans need sections to exist before anything can propose them.

## Decision

1. **A section** has an id, a name and its recipes in order. The name is cleaned and checked as a cookbook's is (1 to 80 characters) and is unique in its cookbook by the same key (`TextKey.Of`). A cookbook has at most 50. An empty section is kept.
2. **A recipe is in one section or in none.** The recipes in no section come first, then each section in its order. That is the cookbook's one order: `Cookbook.RecipeIds` is still the whole flat list, computed, so every reader of it works as before.
3. **Storage.** `CookbookSections` (name, name key, position) and a nullable `CookbookRecipes.SectionId`. The key from a recipe to its section has no delete action: removing a section moves its recipes out in the same transaction. `Position` stays dense across the whole cookbook in flat order; every change renumbers it under the cookbook's row lock. A recipe added goes after the last recipe in no section.
4. **Removing a section** keeps its recipes, at the end of those in no section, in their order.
5. **The order is sent whole:** the recipes in no section, then each section with its recipes. It is refused as `cookbook-order-mismatch` unless it holds every recipe and every section of the cookbook once. A body with no `sections` means none, so a cookbook that has sections refuses it. Moving a recipe between sections and moving a section are this one call; making, renaming and removing a section are their own calls.
6. **Who.** Only the household that has the cookbook makes, renames and removes sections. An editor of a shared cookbook moves recipes between sections and changes the order of sections through the shared order call.
7. **What readers see.** The detail of a cookbook, own or shared, has `sections` with their recipe ids; `recipes` stays the whole list in order. The shared detail includes empty sections, because an editor needs them for the order; the web app hides them outside order mode. The public page and `get_cookbook` leave empty sections out: the public page puts the recipes in no section first and then each section under its heading, and `get_cookbook` prints a section's name above its recipes and gives each recipe its section name.
8. **The archive** writes each cookbook's section names (only when it has any) and each recipe's section name in `cookbooks.json`, still format version 1. A restore makes a new cookbook with them; a name that breaks a rule, repeats or is over the 50th is left out and its recipes go in no section. A cookbook the household already has keeps its sections, and the recipes it lacked go in no section.
9. **Problems.** `no-such-cookbook-section` (404), `cookbook-section-name-invalid` (400, `reason`), `cookbook-section-name-taken` (409), `cookbook-sections-full` (409).

## Costs accepted

1. Two people who change the order at once: the second is refused, as before, and the page loads the cookbook again.
2. An order sent after a section or recipe was added by someone else is refused by the handler; the data source still tolerates one that raced past the check, by putting what it left out last in its own section.
3. A recipe deleted from the household leaves a gap in `Position`; reads order by section, then position, so the order is right.
4. A recipe can be in a section of each cookbook it is in, so moving it in one cookbook does not move it in another.

## Not built

A suggestion by code or a model (added later: see [ADR 0102](0102-suggested-sections.md)), adding a recipe straight into a section, a description or picture for a section, sections inside sections, folding a section, filtering the recipe list by section, sections in the side bar, the recipe page saying which section a recipe is in, MCP tools that change sections, an activity entry for a section, and offline.

## Not chosen

1. **A section as its own ordered list of mixed items.** A cookbook would hold recipes and sections as one list of two kinds of item. Every reader of the flat order would have to flatten it, and a recipe would have two homes.
2. **Sections as tags.** A tag is the household's, not one cookbook's, and has no order of its own in a cookbook.
3. **A whole-layout write that also makes and renames sections.** One call would carry new names and ids as well as the order, so a name refusal, a limit and a mismatch would all come from one body, and an editor who may only move things would send the power to rename.

Added later: see [ADR 0182](0182-a-shelf-of-covers-and-panels-for-a-cookbook.md): a section is named in place, and removing one offers Undo.
