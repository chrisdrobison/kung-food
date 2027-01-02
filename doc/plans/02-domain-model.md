# Domain model

Status: draft for review, 2026-12-06. Names here are defined in the glossary.

## Core idea

A recipe is structured data. The original text is always kept beside the structure, so nothing is lost when parsing is imperfect and the user can always see what the source said.


Yield, times and notes ([ADR 0035](../decisions/0035-yield-times-and-notes.md)) are recipe content: a yield (an exact amount, an optional higher end and unit words), prep, cook and total minutes (1 to 10080, a shown total of prep plus cook is never stored) and up to 20 plain-text notes of at most 2000 characters. The aggregate checks them with typed errors; each is in every version, in the readable history and in restore.

## Aggregates

```mermaid
erDiagram
    Household ||--o{ Member : has
    Household ||--o{ Eater : feeds
    Eater ||--o{ EaterFoodExclusion : "does not eat"
    EaterFoodExclusion }o--|| Food : names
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
5. A leftovers meal that names the meal it comes from must follow it, and that meal's scale must cover it. See [ADR 0053](../decisions/0053-leftovers-in-the-week-plan.md) and [ADR 0692](../decisions/0692-leftovers-and-something-else.md).
6. Everything is scoped to a household. A message carries a `Caller` that only a membership check can make, and a repository method takes the household id; architecture tests fail on one that does not, with a query filter and a write check in the Postgres data source as a second line ([ADR 0007](../decisions/0007-household-scoping.md), [ADR 0065](../decisions/0065-household-scoping-without-row-level-security.md)).
7. Accepting a proposal is one transaction and produces one undoable change.

## Recipe editor implications

The editor edits this structure directly:

1. Groups are draggable containers; lines drag within and between groups, by mouse, touch or Alt with the arrow keys, with each keyboard move announced ([ADR 0018](../decisions/0018-sortablejs-for-drag.md)). Removing a heading moves its lines to the group above; the first group only loses its name.
2. A line is typed as free text ("1 1/2 cups flour, sifted") and parsed as you type into quantity, unit, food and note chips, each correctable. You never fill four separate boxes unless you want to.
3. Pasting a block of text into an ingredient line splits it into lines and detects group headings. A heading is a line with no leading quantity that ends with a colon, is written wholly in capitals or is a Markdown heading, and each one starts a new group after the one pasted into; lines are parsed as typed ones are, and Undo takes a paste back as one change, like any other ([ADR 0180](../decisions/0180-the-recipe-page-is-the-editor.md)).
4. In a step, typing `@` links an ingredient; cook mode shows their scaled amounts beside the step. See [ADR 0019](../decisions/0019-step-ingredient-links.md) and [ADR 0179](../decisions/0179-cook-mode-get-ready-one-step-and-how-it-went.md).
5. Every save is a version. History shows a readable diff, in recipe terms (a line added, an amount changed), never as raw text. Each save keeps a snapshot, `RecipeDiff` in the domain matches groups, lines and steps by id, and restoring an earlier version saves it as a new one.

## Cookbooks

A cookbook is a named, ordered collection of a household's recipes: a name of 1 to 80 characters (unique in the household by `TextKey`, case and accent blind), an optional description of up to 500, and up to 500 recipes in the cookbook's own order. A recipe can be in many cookbooks and does not know them, so recipe versions are unchanged. A cookbook can be created, renamed, described, deleted (the recipes stay), filled from the cookbook page or the recipe page and put in order by drag or by keyboard; deleting a recipe takes it out of every cookbook. It has one of six colours and a cover picture, which is one of its recipes ([ADR 0182](../decisions/0182-a-shelf-of-covers-and-panels-for-a-cookbook.md)). Online only. See [ADR 0041](../decisions/0041-cookbooks.md).

## Eaters

Every member is an eater, and an eater with no login, such as a child, is added, renamed and removed on `/account` under "Who you cook for". Removing one deletes their foods and leaves their cook log verdicts under their name. See [ADR 0057](../decisions/0057-foods-an-eater-does-not-eat.md) and [ADR 0058](../decisions/0058-eaters-in-the-web-app.md).

## Cook log

See [ADR 0045](../decisions/0045-cook-log.md) for the rules; the summary on a recipe is computed from its entries, never stored.

## Tags

A recipe has up to 20 tags, each a label of 1 to 40 characters kept as typed; two labels that differ only in case or accents are one tag (`TagKey`). Tags are recipe content: they are in every version, read in the history as "Tag added: x" and "Tag removed: x", and come back with a restore. A household's tags are the distinct tags of its recipes, counted (`GET .../recipes/tags`). The list can be filtered by tags (a recipe must have all of them), the editor suggests the household's tags as a member types, the recipe view links each tag to the filtered list, and an import offers its page's keywords, category and cuisine as tags the member can remove. See [ADR 0038](../decisions/0038-recipe-tags.md).

## Search

One search box over title, ingredients, tags, notes and cook-log notes, combining full-text, fuzzy matching for typos and semantic similarity ("something like that lemon chicken").

One box above the recipe list searches a recipe's title, ingredient lines, notes and steps with Postgres only: English full-text on unaccented text plus trigram word similarity for typos, ranked full-text first (title above ingredient above note and step), then similarity, then newest, at most 200, each result saying where it matched when not in the title. It is scoped to the household, works offline over the recipes kept on the device (title and ingredient substring), and keeps its text in the address (`?q=`). Tags are searched too: they weigh with the ingredient lines, and a result can say "Tag: weeknight" ([ADR 0038](../decisions/0038-recipe-tags.md)). See [ADR 0037](../decisions/0037-recipe-search.md). Filters are structured: on-hand ingredients, time, eater verdicts, last cooked, cookbook.
