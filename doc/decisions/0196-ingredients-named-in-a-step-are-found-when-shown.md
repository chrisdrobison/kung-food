# 0196: Ingredients named in a step are found when the recipe is shown

Date: 2026-12-25. Status: accepted.

## Context

Issue 599. A step names its ingredients, but only a mention linked by hand with `@` ([0019](0019-step-ingredient-links.md)) was marked. An import or an assistant's save makes no links, so most recipes had none.

## Decision

1. **The web app finds the mentions** when it turns the API's recipe into the page's. It matches the words of each ingredient line against each step, with word lists for plurals, units, preparation, variety and parts. Nothing found is stored.
2. **Links made by hand come first.** Their words and lines are kept, and a found mention never overlaps one.
3. **Close enough, but careful.** The longest name wins, then a line in the group named like the step's group (unless the step says only part of its name), then the closest name. When lines still tie, all are shown, each with its group. A grade does not decide: "brown sugar" is light brown sugar as much as brown sugar. "Garlic powder" is not garlic when only garlic is listed.
4. **On the recipe page a mention is a button** that opens a popover with the ingredient line at the page's scale and units. Cook mode lists the found lines with the step and names a timer by them. A link made by hand still decides the timer's name alone.
5. **The editor shows and saves only links made by hand.**

Web only: no API, domain or database change.

## Why

1. Recipes already saved get it with no backfill.
2. Better rules reach every recipe at once.
3. History, export and the editor hold only what a person chose.

## Costs accepted

1. Found links are English only.
2. A wrong one cannot be dismissed.
3. Exports and the MCP server do not have them.
4. Print and public pages show plain text.
5. A mention's tap area is one line of text high, under the 44 px a control has: a larger one would cover the words above and below.

## Not built

Popovers in cook mode, the print page or the public page; saying that a found mention is wrong; a word for a food the recipe lists under another name ("beef" for "chuck roast").

## Not chosen

1. **A model at import.** It costs money and its output needs approval.
2. **Matching on the server at save.** It needs a backfill, and is stale after an edit.
3. **Storing found links.** They would look like a person's choice and keep an old rule's mistakes.
