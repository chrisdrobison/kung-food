# Domain model

Status: draft for review, 2026-12-06. Names here become the glossary.

## Core idea

A recipe is structured data. The original text is always kept beside the structure, so nothing is lost when parsing is imperfect and the user can always see what the source said.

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

| Term | Meaning |
|---|---|
| Household | The tenant. Owns recipes, pantry, plans, list. |
| Member | A person with a login and a role in the household. |
| Eater | Someone who eats but may not log in (a child). Has dietary flags and gives verdicts. Every member is also an eater. |
| Recipe | Title, description, yield, times, photos, source, ingredient groups, step groups, tags, notes. Versioned. |
| Ingredient group | A named section of ingredients ("Marinade", "Sauce"). A recipe with no sections has one unnamed group. Order is preserved. |
| Ingredient line | Original text, quantity, unit, food (or sub-recipe), preparation note, optional flag, scale mode override. |
| Step | Text, the ingredient lines it uses, detected timers, optional photo. Steps are grouped the same way ingredients are. |
| Food | The shared master entry for an ingredient: names and aliases, category, aisle, densities, scale mode, substitutions. See [04](04-measurement-and-scaling.md). |
| Cook log entry | A record that the recipe was cooked: date, scale, note, verdict per eater. |
| Verdict | One eater's reaction: loved, liked, tolerated, refused, plus an optional note. |
| Cookbook | An ordered collection of recipes, with sections. Shareable. |
| Pantry item | A food in a location with a stock level (have, low, out) and optional amount and use-by date. |
| Planned meal | A slot in a week: a recipe at a scale, or leftovers of another planned meal, or "eating out". |
| Proposal | An AI-produced change awaiting approval: import draft, pantry items, week plan, cookbook reorganisation, density estimate. Has a diff, accept, edit, reject, and undo after accept. |

## Invariants

1. An ingredient line always keeps its original text.
2. Stored quantities are exact and unrounded. Rounding is a display concern.
3. Removing an ingredient group never deletes its lines silently; they move to the adjacent group.
4. A step can only link to ingredient lines of its own recipe.
5. A leftovers meal must follow the meal it comes from, and the source meal's scale must cover it.
6. Everything is scoped to a household. A query without a household scope is a bug, enforced in a pipeline behaviour and by Postgres row-level security as a second line.
7. Accepting a proposal is one transaction and produces one undoable change.

## Recipe editor implications

The editor edits this structure directly:

1. Groups are draggable containers; lines drag within and between groups.
2. A line is typed as free text ("1 1/2 cups flour, sifted") and parsed as you type into quantity, unit, food and note chips, each correctable. You never fill four separate boxes unless you want to.
3. Pasting a block of text into the ingredients area splits it into lines and detects group headings.
4. In a step, typing `@` links an ingredient; linked ingredients show their scaled amount inline in cook mode.
5. Every save is a version. History shows a readable diff.

## Search

One search box over title, ingredients, tags, notes and cook-log notes, combining full-text, fuzzy matching for typos and semantic similarity ("something like that lemon chicken"). Filters are structured: on-hand ingredients, time, eater verdicts, last cooked, cookbook.
