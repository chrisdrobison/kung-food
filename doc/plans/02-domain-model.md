# Domain model

Status: draft for review, 2026-12-06. Names here are defined in the glossary.

## Core idea

A recipe is structured data. The original text is always kept beside the structure, so nothing is lost when parsing is imperfect and the user can always see what the source said.

Built so far: creating, reading and listing a recipe with its groups, lines and steps (issue 111, see Recipes in [01-architecture.md](01-architecture.md)). Invariant 1 and 2 hold there. Invariant 3 holds in the web editor (issue 115), which moves the lines before it saves, and the editor splits a pasted block into lines and groups (issue 116); the server only stores what it is sent. Invariant 4 holds in the domain, the API and the editor (issue 117, [ADR 0019](../decisions/0019-step-ingredient-links.md)). The rest are still plans. A recipe saved from an import also holds its `RecipeProvenance` (issue 134, [ADR 0024](../decisions/0024-saving-an-import-with-provenance.md)): where it came from and how it was read, null for one written by hand, never changed by an edit or a restore and not part of a version snapshot or a diff. A recipe is removed only by undoing the import it came from, with its versions and links (issue 135, [ADR 0026](../decisions/0026-undoing-an-import.md)); there is no general delete yet. Recipe history (issue 118, [ADR 0017](../decisions/0017-recipe-versions-as-snapshots.md)) keeps a snapshot per save and shows a readable diff: see Recipes in [01-architecture.md](01-architecture.md).


Yield, times and notes (issue 172, [ADR 0035](../decisions/0035-yield-times-and-notes.md)) are recipe content: a yield (an exact amount, an optional higher end and unit words), prep, cook and total minutes (1 to 10080, a shown total of prep plus cook is never stored) and up to 20 plain-text notes of at most 2000 characters. The aggregate checks them with typed errors; each is in every version, in the readable history and in restore.

## Aggregates

```mermaid
erDiagram
    Household ||--o{ Member : has
    Household ||--o{ Eater : feeds
    Household ||--o{ Recipe : owns
    Household ||--o{ PantryItem : stocks
    Household ||--o{ WeekPlan : plans
    Household ||--|| ShoppingList : keeps
    Recipe ||--o{ IngredientGroup : contains
    IngredientGroup ||--o{ IngredientLine : contains
    Recipe ||--o{ StepGroup : contains
    StepGroup ||--o{ Step : contains
    Step }o--o{ IngredientLine : uses
    IngredientLine }o--|| Food : "refers to"
    IngredientLine }o--o| Recipe : "or a sub-recipe"
    Recipe ||--o{ CookLogEntry : "cooked as"
    CookLogEntry ||--o{ Verdict : "judged by eater"
    Cookbook }o--o{ Recipe : lists
    Cookbook ||--o{ CookbookShare : "shared with"
    Food ||--o{ FoodPortion : "weighs"
    Food ||--o{ SubstitutionRule : "can replace"
    PantryItem }o--|| Food : is
    WeekPlan ||--o{ PlannedMeal : schedules
    PlannedMeal }o--o| Recipe : cooks
    PlannedMeal }o--o| PlannedMeal : "leftovers of"
```

Terms are defined in the [glossary](../GLOSSARY.md).

## Invariants

1. An ingredient line always keeps its original text.
2. Stored quantities are exact and unrounded. Rounding is a display concern.
3. Removing an ingredient group never deletes its lines silently; they move to the adjacent group.
4. A step can only link to ingredient lines of its own recipe. Enforced in the domain: a link whose line is not in the recipe, or whose span is outside the text or overlaps another, is `RecipeInvalid`.
5. A leftovers meal must follow the meal it comes from, and the source meal's scale must cover it.
6. Everything is scoped to a household. A message carries a `Caller` that only a membership check can make, and a repository method takes the household id; architecture tests fail on one that does not, with Postgres row-level security as a second line ([ADR 0007](../decisions/0007-household-scoping.md), [ADR 0013](../decisions/0013-row-level-security.md)).
7. Accepting a proposal is one transaction and produces one undoable change.

## Recipe editor implications

The editor edits this structure directly:

1. Groups are draggable containers; lines drag within and between groups, by mouse, touch or Alt with the arrow keys, with each keyboard move announced ([ADR 0018](../decisions/0018-sortablejs-for-drag.md)). Removing a group moves its lines to the adjacent group; the only group cannot be removed.
2. A line is typed as free text ("1 1/2 cups flour, sifted") and parsed as you type into quantity, unit, food and note chips, each correctable. You never fill four separate boxes unless you want to.
3. Pasting a block of text into an ingredient line splits it into lines and detects group headings. Built (issue 116): a heading is a line with no leading quantity that ends with a colon, is written wholly in capitals or is a Markdown heading, and each one starts a new group after the one pasted into; lines are parsed as typed ones are, and Undo (a button, or Ctrl or Cmd with Z until the member types) removes exactly what the last paste created.
4. In a step, typing `@` links an ingredient; linked ingredients show their scaled amount inline in cook mode. Built: the picker, the chips under a step and the marked span in the recipe view ([ADR 0019](../decisions/0019-step-ingredient-links.md)); the scaled amount in cook mode is still to come.
5. Every save is a version. History shows a readable diff, in recipe terms (a line added, an amount changed), never as raw text. Built: each save keeps a snapshot, `RecipeDiff` in the domain matches groups, lines and steps by id, and restoring an earlier version saves it as a new one.

## Search

One search box over title, ingredients, tags, notes and cook-log notes, combining full-text, fuzzy matching for typos and semantic similarity ("something like that lemon chicken").

Built (issue 177, [ADR 0037](../decisions/0037-recipe-search.md)): the first slice. One box above the recipe list searches a recipe's title, ingredient lines, notes and steps with Postgres only: English full-text on unaccented text plus trigram word similarity for typos, ranked full-text first (title above ingredient above note and step), then similarity, then newest, at most 50, each result saying where it matched when not in the title. It is scoped to the household, works offline over the recipes kept on the device (title and ingredient substring), and keeps its text in the address (`?q=`). Not built: semantic similarity, tags, cookbooks, filters and cook-log notes. Filters are structured: on-hand ingredients, time, eater verdicts, last cooked, cookbook.
