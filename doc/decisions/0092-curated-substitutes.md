# 0092: Curated substitutes: a hand-written table says what in the pantry can stand in for a food to buy

Date: 2026-12-16. Status: accepted.

## Context

Issue 358, the second slice of epic 24, after the pantry fit ([ADR 0090](0090-pantry-fit-on-recipes.md)). A recipe line whose food is to buy is often something the house can replace: buttermilk with milk and lemon. The plan left open where such a table comes from and under what licence ([plan 06](../plans/06-shopping-pantry-collaboration.md)).

## Decision

1. **The table** (`Pantry/substitutes.json` in the Domain, embedded and read by `Substitutes.Curated`) was written for this project by Claude, from general kitchen knowledge, row by row and not from a source. A row is a catalogue food, the catalogue foods to use for it and one or two sentences saying how, with the ratio and any caveat; a food has several rows, best first. Ratios are facts and the words are ours: no text or table is copied from a source, so it has no licence to keep. The rows for buttermilk, baking powder, cake and self-rising flour, powdered and brown sugar, molasses, heavy cream and butter by oil were then compared with the tables of five US university extension services (North Dakota State, Mississippi State, New Mexico State, Colorado State, Nebraska) and the Wikibooks Cookbook, and those that differed were corrected or lie within what they give. All five tables were then searched for swaps the table lacked: 72 rows were added, in our own words, for the foods the food list has. The rows those sources do not cover were not compared with anything.
2. **What a row may bring in.** A row may bring in a common allergen or meat the replaced food does not have: people know their own allergies, and the table informs rather than decides. Such a row says so ("Has wheat.", "Not vegetarian."), or says to check the label where it depends on the brand, and comes after the rows of the same food that bring in nothing. Review keeps this; no check does. Every food is in the food list, no row uses the food it replaces, and no two rows are alike (`TheSubstitutes` checks these and that each sentence ends in a full stop and has at most 90 characters).
3. **When a row is usable** (`Substitutes.For`): every food of it is in the catalogue and its line fit is on hand or staple (`PantryRules.LineFitOf`), and at least one is on hand. The first usable row in the table is the one given. Substitutes do not chain.
4. **The fit.** Only a to-buy line can become `LineFit.Substitute`; on hand, staple and unrecognised lines are as before. Its food leaves `Missing` and is named in `Substituted`, once each in recipe order, and the line carries the sentences as `Substitute`. Amounts and use-by dates are not looked at.
5. **Eaters.** Both fit handlers read the household's eaters and leave out every row that uses a food any eater has as an allergy or to avoid (`Substitutes.Without`). The next row is tried; with none left the line is to buy.
6. **The planner does not change.** `PantryFit` still counts the food as to buy.
7. **On screen.** The words are what to buy ("Nothing to buy" only when nothing is missing and nothing is unrecognised), then "1 substitute" or "2 substitutes", then "1 to check". "What can I make" orders by fewest things to buy, then fewest substitutes, then the list's order, and the status says how many of the recipes that need nothing use a substitute. The recipe page marks the line "Substitute" and shows the sentences under its name. Add to shopping list starts a substitute line not ticked.

## Why

A table in the Domain is read by a pure function, so the rule is tested without a host and ships with the food list. Keeping what a row may bring in to review is cheaper than a check that would need every food's allergens, which the catalogue does not hold.

## Costs accepted

1. The eater check goes by catalogue food: someone who lists only milk is still offered butter.
2. Amounts are ignored, also when the recipe already uses the substitute's food elsewhere.
3. The ratios are US measures and are not worked out for the recipe's amount.
4. The ratios are not tested by cooking.
5. The planner and the recipe page now differ on a food with a substitute.

## Not built

Similar foods by embedding, a model's suggestion, the amount worked out for the recipe's own amount or scale, metric ratios, substitutes in the planner, cook mode, MCP or the shopping list, a household's own substitutes, and sorting by "expiring soon". Similar foods were added later: see ADR 0110. A model's suggestion was added later: see ADR 0113.

## Not chosen

1. **A published dataset.** Recipe1MSubs (Meta), MISKG and Historical Culinary Substitutions are CC BY-NC and name pairs, with no ratio in the first two. The Maastricht healthy-food-subs data is MIT, but pairs USDA foods by nutrition, with no ratio. The Wikibooks table is CC BY-SA and has about 15 foods. The extension tables are the best, with 30 to 190 foods, and are copyrighted, at most free for educational use.
2. **Storing the table in Postgres.** Nothing edits it at run time, and a file checked in is reviewed with the code that reads it.
3. **Structured ratios.** Without amounts worked out, a number a program could use would never be used; the sentence is what people read.

Added later: the file moved to `src/KungFood.Domain/Data/`, see [0154](0154-reference-data-in-one-folder.md).
