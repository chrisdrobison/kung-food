---
title: Introduction
description: What Kung Food is, its status, its design principles and its terminology.
---

# Kung Food

Kung Food is a self-hosted recipe manager for households. It stores recipes as structured data, so they can be scaled, cooked from, planned into a week and merged into a shared shopping list.

It has no built-in chatbot. AI is used in two places:

- **Server-side helpers** for narrow tasks, such as extracting a recipe from a web page or a photo.
- **An MCP server**, so members can use Kung Food from their own Claude or ChatGPT.

## Status

Kung Food is in active development. Recipes, import, scaling, cook mode, export, the week plan, menus with a timeline for a special day, the shopping list and the MCP server have first versions. The pantry and shared cookbooks are in progress.

The [roadmap](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/08-roadmap.md) tracks what is built.

## Principles

1. **Structured recipes.** A recipe is ingredient groups, each line with an amount and a food, and steps that reference their ingredients. Scaling, shopping and planning depend on this.
2. **AI proposes, people approve.** Model output is saved only after a person accepts it.
3. **Deterministic maths.** Arithmetic, unit conversion, rounding and list merging are tested code. Models never do quantity maths.
4. **No lock-in.** Everything can be exported and restored.
5. **Low-maintenance pantry.** Pantry items are have, low or out by default; exact stock counts are optional.
6. **Desktop and mobile.** Each has its own layout.

See [vision and scope](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/00-vision-and-scope.md) for the background.

## Terminology

These terms mean the same thing in the docs and the code.

| Term | Meaning |
|---|---|
| Household | The people who share recipes, plans and a shopping list, kept apart from every other household. |
| Member | A person who signs in and belongs to a household. |
| Eater | Someone who eats, such as a child, who may never sign in. Every member is also an eater. |
| Ingredient line | One ingredient in a recipe: the text as written, plus the amount, unit and food read from it. |
| Food | An entry in the food catalogue, such as "chicken thigh", that ingredient lines are matched to. |
| Proposal | A change waiting for a person to accept it. Anything a model suggests arrives this way. |
| Slice | One area of the system, such as Recipes or Shopping, with its own commands, queries and handlers. |

The full [glossary](https://github.com/chrisdrobison/kung-food/blob/main/doc/GLOSSARY.md) is in the repository.

## Next steps

- [Self-hosting](self-hosting/index.md)
- [Install the app](install.md)
- [Connect Claude or ChatGPT](connect.md)
- [Architecture](architecture.md)
- [Contributing](contributing.md)
- [Testing](testing.md)
