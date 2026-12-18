---
title: Introduction
description: What Kung Food is, how far it has got, the principles behind it and the words it uses.
---

# Kung Food

Kung Food is a household recipe system you run yourself. It gets every recipe you own into one place. It makes each one pleasant to read, edit, scale and cook from. It plans the week and keeps one shopping list for the house.

It has no chatbot of its own. AI shows up in two ways:

- **Small helpers on the server**, each doing one bounded job, such as reading an imported page or a photo of a recipe.
- **An MCP server**, so each person can drive Kung Food from their own Claude or ChatGPT.

## Status

Kung Food is in active development. Recipes, import, scaling, cook mode, export, the week plan, the shopping list and the MCP server have first versions. So do the pantry and shared cookbooks, which are growing now.

The [roadmap](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/08-roadmap.md) says what is built and what is not, item by item.

## Principles

1. **Structured, not a text box.** A recipe is groups of ingredients, each with an amount and a food, and steps that know which ingredients they use. Scaling, shopping and planning all depend on this.
2. **AI proposes, people approve.** Anything a model produces is a draft. Nothing it writes is saved until a person accepts it.
3. **Exact where it counts.** Arithmetic, unit conversion, rounding and list merging are plain code with tests. A model never does the maths.
4. **No lock-in.** Export everything and restore it, from the first release.
5. **Low upkeep beats precision.** The pantry is have, low or out by default, because exact stock counts are why people give up.
6. **Desktop and phone are both first-class.** Each gets its own layout, not a squeezed or stretched copy of the other.

The [vision and scope](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/00-vision-and-scope.md) explains where these came from.

## The words it uses

Each word has one meaning, in the docs and in the code.

| Word | Meaning |
|---|---|
| Household | The people who share recipes, plans and a shopping list, kept apart from every other household. |
| Member | A person who signs in and belongs to a household. |
| Eater | Someone who eats, such as a child, who may never sign in. Every member is also an eater. |
| Ingredient line | One ingredient in a recipe: the text as written, plus the amount, unit and food read from it. |
| Food | An entry in the food catalogue, such as "chicken thigh", that ingredient lines are matched to. |
| Proposal | A change waiting for a person to accept it. Anything a model suggests arrives this way. |
| Slice | One area of the system, such as Recipes or Shopping, with its own commands, queries and handlers. |

The [glossary](https://github.com/chrisdrobison/kung-food/blob/main/doc/GLOSSARY.md) has every other word.

## Where next

- [Self-hosting](self-hosting/index.md): run it on your own server.
- [Connect Claude or ChatGPT](connect.md): use it from your own assistant.
- [Architecture](architecture.md): how the system is put together.
- [Contributing](contributing.md): set up, build and send a change.
- [Testing](testing.md): which tests go where.
